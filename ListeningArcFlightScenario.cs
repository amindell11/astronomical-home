#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using Capture.Views;
using Game.Preview;
using Game.Preview.Flight;
using NUnit.Framework;
using Ships.Command;
using Substrate;
using Substrate.Sectors.Elements.Terrain;
using Substrate.Sectors.Factions;
using Substrate.Sessions;
using Substrate.Services.Locales;
using Tests.PlayMode.Recording;
using UnityEditor;
using UnityEngine;

namespace Tests.PlayMode.Scenarios
{
    /// <summary>
    /// Flight proof for the Listening Arc in the Veil sector: a scripted Vanguard flies the gap while a Veil minion
    /// waits behind the near shoulder; logs the pursuer's sightline each step and the hero's hull. It then parks both
    /// ships between the receiver bank and the relay, so the closing frames sit at the base flight zoom with the
    /// bank and relay in view. The FMOD debug overlay is hidden for the run and restored after.
    /// </summary>
    public sealed class ListeningArcFlightScenario : CaptureScenario
    {
        private const float SimSeconds = 11f;
        private const float HoldSeconds = 2f;
        private const float BaseZoom = 15f;

        public override GizmoCaptureProfile Profile => GizmoCaptureProfile.None;
        protected override DiagnosticViewConfig View => new() { minHalfHeight = BaseZoom, padding = 4f };

        public override SectorEntry SectorEntry
        {
            get
            {
                var run = AssetDatabase.LoadAssetAtPath<SectorRun>("Assets/Settings/Game/SurvivalTrialRun.asset");
                var veil = AssetDatabase.LoadAssetAtPath<Faction>("Assets/Settings/Factions/Veil.asset");
                var row = run.Sectors.First(r => r.faction == veil);
                var locale = row.locale ? row.locale : AssetDatabase.LoadAssetAtPath<LocaleSky>("Assets/Prefabs/Locales/IllustratedBlue.prefab");
                var pinned = row.WithLocale(locale);
                pinned.random = false;
                // The runner loads the sector hero-less, and a combat sector's director says so once.
                UnityEngine.TestTools.LogAssert.Expect(LogType.Error,
                    "WaveDirector on 'WaveDirector' has no hero — director is inert.");
                return pinned;
            }
        }

        public override IEnumerator Run()
        {
            var overlay = FmodOverlay.Hide();
            try
            {
                var routine = Fly();
                while (routine.MoveNext()) yield return routine.Current;
            }
            finally
            {
                overlay.Restore();
            }
        }

        private IEnumerator Fly()
        {
            var element = Session.ActiveSector.GetComponentInChildren<ListeningArc>(true);
            Assert.IsNotNull(element, "Veil sector has a Listening Arc element");
            Assert.Greater(element.transform.childCount, 0, "The arc is placed in the Veil sector");
            var arc = element.transform.GetChild(0);
            var gap = GamePlane.WorldPointToPlane(arc.position);
            var heading = GamePlane.WorldDirToPlane(arc.up).normalized;
            var side = GamePlane.WorldDirToPlane(arc.right).normalized;
            Debug.Log($"[arc] gap {gap} heading {heading} obstacles {element.Obstacles.Count} clearings {element.Clearings.Count}");

            var vanguardPrefab = AssetDatabase.LoadAssetAtPath<Ships.Ship>("Assets/Prefabs/Ships/Vanguard.prefab");
            var hero = StagedMoments.Fly(Session.Units, vanguardPrefab, 0,
                GamePlane.PlanePointToWorld(gap - heading * 22f),
                GamePlane.PlanePose(GamePlane.Normal, GamePlane.PlaneDirToWorld(heading)));
            var pilot = (ScriptedPilot)hero.Flight;

            var veil = AssetDatabase.LoadAssetAtPath<Faction>("Assets/Settings/Factions/Veil.asset");
            var rank = veil.Minion;
            var pursuer = Session.Units.SpawnShip(rank.ship, rank.pilot, 1,
                GamePlane.PlanePointToWorld(gap + heading * 14f - side * 26f),
                GamePlane.PlanePose(GamePlane.Normal, GamePlane.PlaneDirToWorld(-heading)),
                field: Session.ActiveSector.ObstacleField);

            yield return Film(hero, pursuer);
            var steps = Mathf.CeilToInt(SimSeconds / Time.fixedDeltaTime);
            var blockedFrames = 0;
            var minAcross = float.MaxValue;
            var maxAcross = float.MinValue;
            var startHealth = hero.HealthPct;
            for (var i = 0; i < steps && hero && pursuer; i++)
            {
                var offset = GamePlane.WorldPointToPlane(hero.transform.position) - gap;
                var past = Vector2.Dot(offset, heading);
                if (Mathf.Abs(past) < 8f)
                {
                    var across = Vector2.Dot(offset, side);
                    minAcross = Mathf.Min(minAcross, across);
                    maxAcross = Mathf.Max(maxAcross, across);
                }
                pilot.Command = new FlightInput { thrust = 0.55f, strafe = past > 9f ? 0.6f : 0f };
                var blocked = Physics.Linecast(pursuer.transform.position, hero.transform.position, out var hit,
                    1 << LayerIds.Asteroid, QueryTriggerInteraction.Ignore);
                if (blocked) blockedFrames++;
                if (i % 25 == 0)
                    Debug.Log($"[arc] t={i * Time.fixedDeltaTime:F1} hero {offset} " +
                              $"v {hero.Rigidbody.linearVelocity.magnitude:F1} pursuer {GamePlane.WorldPointToPlane(pursuer.transform.position) - gap} " +
                              $"hp {hero.HealthPct:F2} sight {(blocked ? "blocked by " + hit.collider.transform.parent.name + "/" + hit.collider.name : "open")}");
                yield return new WaitForFixedUpdate();
            }
            Assert.IsTrue(hero, "The hero survives the gap run");
            Debug.Log($"[arc] done: sight blocked {blockedFrames}/{steps} steps; hero hp {startHealth:F2}->{hero.HealthPct:F2}; " +
                      $"hero past gap {Vector2.Dot(GamePlane.WorldPointToPlane(hero.transform.position) - gap, heading):F1}; " +
                      $"lateral offset while within 8 u of the gap {minAcross:F2}..{maxAcross:F2}");

            // Park both ships midway between the bank and the relay's core: the diagnostic view then frames at its
            // minimum half height, the base flight zoom.
            var bank = arc.Find("Receiver Bank");
            var core = arc.Find("Relay/Core");
            Assert.IsNotNull(bank, "The arc carries its receiver bank");
            Assert.IsNotNull(core, "The arc carries its relay core");
            var mid = (GamePlane.WorldPointToPlane(bank.position) + GamePlane.WorldPointToPlane(core.position)) / 2f;
            Park(hero, mid - side * 1.5f, heading);
            Park(pursuer, mid + side * 1.5f, heading);
            pilot.Command = default;
            Debug.Log($"[arc] parked at {mid - gap} from the gap; bank {GamePlane.WorldPointToPlane(bank.position) - gap} core {GamePlane.WorldPointToPlane(core.position) - gap}");
            var hold = Mathf.CeilToInt(HoldSeconds / Time.fixedDeltaTime);
            for (var i = 0; i < hold && hero && pursuer; i++)
            {
                hero.Rigidbody.linearVelocity = Vector3.zero;
                pursuer.Rigidbody.linearVelocity = Vector3.zero;
                yield return new WaitForFixedUpdate();
            }
            var cam = Camera.allCameras.Where(c => c.orthographic).OrderByDescending(c => c.depth).FirstOrDefault();
            Debug.Log($"[arc] closing view: {(cam ? $"{cam.name} ortho {cam.orthographicSize:F1} at {GamePlane.WorldPointToPlane(cam.transform.position) - gap}" : "no orthographic camera")}");
        }

        private static void Park(Ships.Ship ship, Vector2 at, Vector2 heading)
        {
            ship.Rigidbody.position = GamePlane.PlanePointToWorld(at);
            ship.Rigidbody.rotation = GamePlane.PlanePose(GamePlane.Normal, GamePlane.PlaneDirToWorld(heading));
            ship.Rigidbody.linearVelocity = Vector3.zero;
            ship.Rigidbody.angularVelocity = Vector3.zero;
        }

        /// <summary>The play-in-editor FMOD debug overlay switch, read live by the FMOD runtime each frame.</summary>
        private sealed class FmodOverlay
        {
            private readonly object storage;
            private readonly FieldInfo value;
            private readonly FieldInfo hasValue;
            private readonly object savedValue;
            private readonly bool savedHasValue;

            private FmodOverlay(object storage)
            {
                this.storage = storage;
                value = Field(storage.GetType(), "Value");
                hasValue = Field(storage.GetType(), "HasValue");
                savedValue = value.GetValue(storage);
                savedHasValue = (bool)hasValue.GetValue(storage);
            }

            public static FmodOverlay Hide()
            {
                foreach (var asset in AssetDatabase.LoadAllAssetsAtPath("Assets/Resources/FMOD/FMODStudioSettings.asset"))
                {
                    if (!asset) continue;
                    var identifier = TryField(asset.GetType(), "identifier");
                    if (identifier == null || (string)identifier.GetValue(asset) != "playInEditor") continue;
                    var properties = Field(asset.GetType(), "Properties").GetValue(asset);
                    var overlay = new FmodOverlay(Field(properties.GetType(), "Overlay").GetValue(properties));
                    overlay.value.SetValue(overlay.storage, Enum.ToObject(overlay.value.FieldType, 0));
                    overlay.hasValue.SetValue(overlay.storage, true);
                    return overlay;
                }
                throw new InvalidOperationException("The FMOD settings carry no play-in-editor platform to hide its overlay on.");
            }

            public void Restore()
            {
                value.SetValue(storage, savedValue);
                hasValue.SetValue(storage, savedHasValue);
            }

            private static FieldInfo Field(Type type, string name) =>
                TryField(type, name) ?? throw new MissingFieldException(type.Name, name);

            private static FieldInfo TryField(Type type, string name)
            {
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
                for (; type != null; type = type.BaseType)
                {
                    var field = type.GetField(name, flags);
                    if (field != null) return field;
                }
                return null;
            }
        }
    }
}
#endif
