using System;
using System.IO;
using System.Linq;
using Combat.Weapons;
using Game.Runs;
using Loot;
using Ships.Loadout;
using Ships.Weapons;
using Substrate.Results;
using Substrate.Sectors.Elements.Phases;
using Substrate.Sectors.Elements.Stations;
using Substrate.Sessions;
using UnityEngine;

namespace Game.Dev
{
    [Serializable]
    internal sealed class EvidenceSetup
    {
        internal const string FileName = "evidence.json";

        public string id;
        public string label;
        public string instruction;
        public string sector;
        public string ship;
        public string primary;
        public string secondary;
        public string mod;
        public string offer;

        internal static EvidenceSetup ReadPlayerFile()
        {
#if UNITY_EDITOR
            return null;
#else
            var path = Path.Combine(Application.streamingAssetsPath, FileName);
            if (!File.Exists(path)) return null;
            try
            {
                return JsonUtility.FromJson<EvidenceSetup>(File.ReadAllText(path))
                    ?? throw new FormatException($"'{path}' has no evidence setup.");
            }
            catch (ArgumentException error)
            {
                throw new FormatException($"'{path}' has invalid evidence JSON.", error);
            }
#endif
        }

        internal void Validate(GameHost host) => Resolve(host);

        internal Resolved Resolve(GameHost host)
        {
            RequireToken(nameof(id), id);
            RequireToken(nameof(label), label);
            if (string.IsNullOrWhiteSpace(instruction))
                throw new ArgumentException("Evidence instruction is required.", nameof(instruction));
            if (string.IsNullOrWhiteSpace(sector))
                throw new ArgumentException("Evidence sector faction is required.", nameof(sector));
            if (!string.IsNullOrEmpty(mod) && !string.IsNullOrEmpty(offer))
                throw new ArgumentException("Choose either a starting mod or a station offer.");

            if (!host.playerRig || !host.sessionProfile.presentation)
                throw new InvalidOperationException("Evidence needs a GameHost with a player rig and presentation enabled.");

            var run = host.sessionProfile.run;
            run.CheckListing();
            var layout = run.Sectors.FirstOrDefault(candidate =>
                string.Equals(candidate.Faction.id, sector, StringComparison.OrdinalIgnoreCase));
            if (!layout)
                throw new ArgumentException($"No evidence sector flies faction '{sector}'. Available factions: " +
                    string.Join(", ", run.Sectors.Select(candidate => candidate.Faction.id)) + ".", nameof(sector));
            var visit = SectorRun.Stage(layout, 0, layout.Locales[0]);

            var hangar = host.hangarOffer;
            if (!hangar || !hangar.starter)
                throw new InvalidOperationException("Evidence needs the GameHost hangar loadout and its starter ship.");
            var chassis = string.IsNullOrEmpty(ship) ? hangar.starter : Find(hangar.ships, ship, nameof(ship));
            var mounts = chassis.Weapons;
            var weapon = string.IsNullOrEmpty(primary)
                ? (mounts ? mounts.PrimaryMountPrefab : null) : Find(hangar.weapons, primary, nameof(primary));
            var ordnance = string.IsNullOrEmpty(secondary)
                ? (mounts ? mounts.SecondaryMountPrefab : null) : Find(hangar.weapons, secondary, nameof(secondary));
            WeaponsController.RequireKinds($"Evidence '{id}'", weapon, ordnance);
            var loadout = new ShipLoadout(chassis, weapon, ordnance);

            var startingMod = ResolveMod(host, loadout, mod, nameof(mod));
            var stationOffer = ResolveMod(host, loadout, offer, nameof(offer));
            if (stationOffer)
            {
                var station = layout.Module<ModStation>();
                var spine = layout.Module<PhaseSpineModule>();
                if (!station || !station.enabled || !station.gameObject.activeSelf || station.AuthoredCount == 0 ||
                    (spine && spine.GuardedSites))
                    throw new ArgumentException($"Sector '{layout.name}' has no mod station open on arrival to offer '{offer}'.",
                        nameof(offer));
            }

            return new Resolved(visit, loadout, startingMod, stationOffer);
        }

        internal string NewRecordPath() => Path.Combine(
            ResultsRoot.Folder("evidence"), $"setup-{id}", Guid.NewGuid().ToString("N"), RunRecordStore.FileName);

        private static void RequireToken(string field, string value)
        {
            if (!BuildIdentity.TryAcceptLabel(value ?? string.Empty, out var failure))
                throw new ArgumentException($"Invalid evidence {field}. {failure}", field);
        }

        private static T Find<T>(T[] choices, string name, string field) where T : UnityEngine.Object
        {
            var found = choices?.FirstOrDefault(choice => choice && choice.name == name);
            if (found) return found;
            throw new ArgumentException($"Unknown evidence {field} '{name}'. Use its exact asset name.", field);
        }

        private static LullMod ResolveMod(GameHost host, ShipLoadout loadout, string name, string field)
        {
            if (string.IsNullOrEmpty(name)) return null;
            var selected = Find(host.lullMods ? host.lullMods.mods : null, name, field);
            if (!LullModStack.FitsLoadout(selected, loadout))
                throw new ArgumentException($"Evidence {field} '{name}' does not fit the initial loadout on '{loadout.Ship.name}'.",
                    field);
            return selected;
        }

        internal sealed class Resolved
        {
            private readonly ShipLoadout loadout;

            // Shoal lists its darker locale first; the trial opens in the bright one.
            private int localeIndex = 1;

            internal DealtSector Visit { get; }
            internal LullMod StartingMod { get; }
            internal LullMod StationOffer { get; }

            internal Resolved(DealtSector visit, ShipLoadout loadout, LullMod startingMod, LullMod stationOffer)
            {
                Visit = visit;
                this.loadout = loadout;
                StartingMod = startingMod;
                StationOffer = stationOffer;
            }

            internal DealtSector NextVisit()
            {
                var layout = Visit.Layout;
                var visit = SectorRun.Stage(layout, 0, layout.Locales[localeIndex % layout.Locales.Count]);
                localeIndex = (localeIndex + 1) % layout.Locales.Count;
                return visit;
            }

            internal void ApplyLoadout(PlayerRig rig)
            {
                rig.Loadout.Ship = loadout.Ship;
                rig.Loadout.PrimaryWeapon = loadout.PrimaryWeapon;
                rig.Loadout.SecondaryWeapon = loadout.SecondaryWeapon;
                rig.ApplyLoadout();
            }
        }
    }
}
