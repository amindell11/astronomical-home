using System;
using System.Collections;
using System.Collections.Generic;
using Asteroids.Fields.Core;
using Objectives;
using Ships;
using Substrate.Sectors.Elements.Hunt;
using Substrate.Sectors.Elements.Phases;
using Substrate.Sectors.Elements.Placement;
using Substrate.Sectors.Elements.Stations.Visual;
using Substrate.Services.Objectives;
using Substrate.Sessions;
using UnityEngine;

namespace Substrate.Sectors.Elements.Stations
{
    /// <summary>
    /// A sector's stations of one kind: the authored body plus copies of it, as many as the kind asks for. At
    /// setup stations use distinct authored sites or random points spaced from stations placed first.
    /// The guided opening replaces the leading kind's first site. Each station's position determines
    /// its asteroid clearing and palette. A station shows on the first tick its kind offers it, marked as a find, until it closes:
    /// when its supply is spent, or when the kind stops offering it, by default at the sector's hunt release.
    /// Closing spends the supply unless the kind keeps it and opens again. A sector with no hunt keeps them
    /// live. Arrival events wait for confirmation when the station requires it. A kind supplies
    /// its effect and may also watch every shown station, dark ones included.
    /// The arc and its rulings: https://github.com/amindell11/astronomical-home/issues/1319
    /// </summary>
    public abstract class FindStation : SectorModule
    {
        [Tooltip("The model with its zone and lit parts; copied per station and hidden until placed.")]
        [SerializeField] private FindStationBody body;
        [Tooltip("The sector's opening hunt, read for its release, which darkens every live station; unset for none.")]
        [SerializeField] private SectorHunt hunt;
        [Tooltip("Other kinds' stations, read at setup for their points so none of these lands beside one.")]
        [SerializeField] private FindStation[] spacedFrom = { };
        [Tooltip("The find icon its minimap marker and edge pointer show.")]
        [SerializeField] private Sprite icon;

        [Header("Placement")]
        [Tooltip("Plane distances from the hero's start the stations are placed between.")]
        [SerializeField, Min(0f)] private float distanceMin = 120f;
        [SerializeField, Min(0f)] private float distanceMax = 180f;
        [Tooltip("Least plane distance from a station to another of its kind or of a spaced-from kind.")]
        [SerializeField, Min(0f)] private float spacing = 60f;
        [Tooltip("Plane radius around each station the asteroid field leaves empty.")]
        [SerializeField, Min(0f)] private float clearRadius = 35f;
        [Tooltip("Random points tried; the last gate-clear point is used when none meets station spacing.")]
        [SerializeField, Min(1)] private int placementAttempts = 8;
        [Tooltip("Flight-plane offsets in world units from the player start. With an empty list, stations use the distance ring. Otherwise, list at least as many sites as the kind places. The guided opening replaces the first mod site with its lead point. Other authored sites are drawn without replacement.")]
        [SerializeField] private Vector2[] authoredOffsets = { };

        private readonly List<Station> stations = new();
        private readonly List<GameObject> copies = new();
        private Ship hero;
        private IObjectiveService objectives;

        protected IObjectiveService Objectives => objectives;
        protected bool PresentationEnabled { get; private set; }
        public Sprite Icon => icon;

        /// <summary>The hero reached a station for the first time: station kind.</summary>
        public event Action<StationKind> Arrived;

        /// <summary>The hero claimed a find, on its first arrival: station kind.</summary>
        public event Action<StationKind> FindClaimed;

        public abstract StationKind Kind { get; }

        public IReadOnlyList<Station> Stations => stations;

        public float ClearRadius => clearRadius;

        protected abstract int StationsPerSector { get; }

        protected virtual bool PinAuthoredSites => false;

        protected Vector2 AuthoredOffset(int index) => authoredOffsets[index];

        /// <summary>This kind's first station takes the guided opening's lead point; every other kind spaces from it.</summary>
        public virtual bool LeadsOpening => false;

        /// <summary>What each station holds to give when it is placed.</summary>
        protected abstract float Supply { get; }

        /// <summary>The hero flew into a live station this tick, the first time or back again, before its visit.</summary>
        protected virtual void Enter(Station station) { }

        protected virtual bool NeedsConfirm(Station station, int index) => false;

        protected virtual bool ConsumeConfirm(Station station, int index) => false;

        /// <summary>The hero sits in a live station this tick, after its arrival events.</summary>
        protected abstract void Visit(Station station, Ship hero, float deltaTime);

        /// <summary>Every shown station each tick, dark ones too, after any closing or reopening.</summary>
        protected virtual void Watch(Station station, float deltaTime) { }

        /// <summary>The player should go get this offered, lit station now; written to its find marker each tick.</summary>
        protected virtual bool Wanted(Station station, Ship hero) => false;

        protected void CheckPlacement(DealtSector dealt, int count, bool pinAuthoredSites = false)
        {
            if (count > 0)
                _ = DressOf(dealt.Layout);
            if (pinAuthoredSites ? authoredOffsets.Length != count : authoredOffsets.Length > 0 && authoredOffsets.Length < count)
                throw new InvalidOperationException(
                    $"{GetType().Name} on '{name}' in sector '{dealt.Layout.name}': it places {count} stations of kind {Kind}, but the authored site count is {authoredOffsets.Length}.");
        }

        private StationDress DressOf(Sector sector)
        {
            var dress = sector.StationDress;
            if (dress.palettes == null || dress.palettes.Length == 0)
                throw new InvalidOperationException(
                    $"{GetType().Name} on '{name}' places stations, and sector '{sector.name}' has no station palettes.");

            var model = dress.ModelFor(Kind);
            if (!model)
                throw new InvalidOperationException(
                    $"{GetType().Name} on '{name}' places {Kind} stations, and sector '{sector.name}' has no dressed model for them.");
            return dress;
        }

        protected virtual bool Open => !(hunt && hunt.Released);

        /// <summary>Seconds until the kind stops offering this station as things stand; infinite while no closing time is known.</summary>
        protected virtual float OpenSecondsLeft(int index) =>
            !hunt || !hunt.Alarmed ? float.PositiveInfinity : hunt.GraceSecondsLeft;

        protected bool HuntLive => hunt && hunt.isActiveAndEnabled;

        protected bool GuidedOpening => hunt && hunt.WaitsForPick;

        public bool Offered(int index) => !stations[index].Spent && Offers(index);

        protected virtual bool Offers(int index) => Open;

        protected virtual void CloseStation(Station station) => station.GoDark();

        public override IEnumerator Setup(SectorBuildContext ctx)
        {
            if (!body || !body.Zone || !body.Lit || !body.Marker || !icon || ctx.Objectives == null || !ctx.Sector
                || !body.Zone.transform.IsChildOf(body.transform) || !body.Lit.transform.IsChildOf(body.transform)
                || !body.Marker.transform.IsChildOf(body.Lit.transform))
                throw new InvalidOperationException(
                    $"{GetType().Name} on '{name}' needs its icon, objective service, sector, body, a zone and lit parts under the body, and a marker under the lit parts.");
            if (Array.Exists(spacedFrom, other => !other))
                throw new InvalidOperationException($"{GetType().Name} on '{name}' has an empty spaced-from entry.");

            var opening = OpeningLayout.Of(ctx);
            var lead = LeadsOpening ? opening : null;
            var reservations = GateReservations(ctx.Sector);
            CheckAuthoredGateSites(ctx.Sector.StartPoint, lead, reservations);

            hero = ctx.Hero;
            PresentationEnabled = ctx.PresentationEnabled;
            objectives = ctx.Objectives;
            ClearStations();
            body.gameObject.SetActive(false);
            StationDress dress = default;
            if (StationsPerSector > 0)
            {
                dress = DressOf(ctx.Sector);
                body.SwapModel(dress.ModelFor(Kind));
            }
            var taken = new List<Vector3>();
            foreach (var kind in spacedFrom)
                foreach (var other in kind.Stations)
                    taken.Add(other.Position);
            if (opening is { } reserved)
                taken.Add(GamePlane.PlanePointToWorld(reserved.Station));
            var sites = DrawSites(StationsPerSector, lead.HasValue ? 1 : 0);
            for (var i = 0; i < StationsPerSector; i++)
            {
                var station = i == 0 ? new Station(body) : Copy();
                Vector3 point;
                if (i == 0 && lead is { } guided)
                    point = GamePlane.PlanePointToWorld(guided.Station);
                else if (sites != null)
                    point = GamePlane.PlanePointToWorld(ctx.Sector.StartPoint + sites[i]);
                else
                    point = SpacedPoint.Around(ctx.Sector.StartPoint, distanceMin, distanceMax, placementAttempts, taken, spacing, reservations);
                taken.Add(point);
                station.Reset(Supply, hero, point);
                station.Model.Wear(dress.PaletteAt(point));
                stations.Add(station);
            }
            yield break;
        }

        private ExclusionVolume[] GateReservations(Sector sector)
        {
            var spine = sector.Module<PhaseSpineModule>();
            if (!spine || spine.FixedGateClearing(sector) is not { } gate) return Array.Empty<ExclusionVolume>();
            gate.Radius += clearRadius;
            return new[] { gate };
        }

        private void CheckAuthoredGateSites(Vector2 start, OpeningLayout? lead, ExclusionVolume[] reservations)
        {
            if (StationsPerSector == 0 || reservations.Length == 0) return;
            void Check(Vector2 point)
            {
                if (!ClearPoint.Outside(point, reservations[0]))
                    throw new InvalidOperationException($"{name}: {Kind} station site at {point} overlaps the fixed jump gate.");
            }

            if (lead is { } guided) Check(guided.Station);
            var first = lead.HasValue ? 1 : 0;
            if (StationsPerSector <= first) return;
            for (var i = first; i < authoredOffsets.Length; i++)
                Check(start + authoredOffsets[i]);
        }

        // Shuffle a copy to preserve authored offsets between visits.
        private Vector2[] DrawSites(int count, int firstSiteToDraw)
        {
            if (PinAuthoredSites) return authoredOffsets;
            if (authoredOffsets.Length == 0) return null;
            var sites = (Vector2[])authoredOffsets.Clone();
            for (var i = firstSiteToDraw; i < count; i++)
            {
                var j = UnityEngine.Random.Range(i, sites.Length);
                (sites[i], sites[j]) = (sites[j], sites[i]);
            }
            return sites;
        }

        public override IEnumerator Teardown(SectorBuildContext ctx)
        {
            ClearStations();
            body.gameObject.SetActive(false);
            hero = null;
            PresentationEnabled = false;
            objectives = null;
            yield break;
        }

        private void Update()
        {
            if (!hero || !hero.gameObject.activeInHierarchy) return;
            Tick(Time.deltaTime);
        }

        private void Tick(float deltaTime)
        {
            for (var i = 0; i < stations.Count; i++)
            {
                var station = stations[i];
                var offered = Offered(i);
                if (!station.Body.activeSelf)
                {
                    if (offered) station.Show(MarkFind(station));
                    continue;
                }

                if (offered && station.Closed) station.Reopen(MarkFind(station));
                else if (!offered && !station.Spent && !station.Closed) CloseStation(station);

                Watch(station, deltaTime);
                if (!offered) continue;
                station.Want(Wanted(station, hero));
                station.Drain(OpenSecondsLeft(i));

                var entered = station.Zone.IsPlayerInZone && !station.Inside;
                station.Inside = station.Zone.IsPlayerInZone;
                if (!station.Inside) continue;
                if (NeedsConfirm(station, i))
                {
                    if (!ConsumeConfirm(station, i)) continue;
                    entered = true;
                }

                if (!station.HasArrived)
                {
                    station.HasArrived = true;
                    Arrived?.Invoke(Kind);
                    FindClaimed?.Invoke(Kind);
                }
                if (entered) Enter(station);
                Visit(station, hero, deltaTime);
            }
        }

        private FindMarker MarkFind(Station station) =>
            objectives.MarkFind(station.Body.transform, icon, FindColours.Of(Kind), OfferOf(Kind));

        private static FindOffer OfferOf(StationKind kind) => kind switch
        {
            StationKind.Repair => FindOffer.Repair,
            StationKind.Mod => FindOffer.Upgrade,
            StationKind.Armory => FindOffer.Weapon,
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "A station kind with no find offer."),
        };

        private Station Copy()
        {
            var copy = Instantiate(body, body.transform.parent);
            copies.Add(copy.gameObject);
            return new Station(copy);
        }

#if UNITY_EDITOR
        internal IEnumerable<Vector2> AuthoredSites(Sector sector, OpeningLayout? opening)
        {
            var count = StationsPerSector;
            if (count == 0) yield break;
            var lead = LeadsOpening ? opening : null;
            if (lead is { } guided) yield return guided.Station;
            var first = lead.HasValue ? 1 : 0;
            // Random order still visits every site when the draw exhausts the list.
            if (authoredOffsets.Length != count) yield break;
            for (var i = first; i < count; i++)
                yield return sector.StartPoint + authoredOffsets[i];
        }

        internal void PlaceLead(Vector3 position)
        {
            var root = new GameObject("Lead station");
            root.transform.SetParent(transform, false);
            var zoneObject = new GameObject("Zone");
            zoneObject.transform.SetParent(root.transform, false);
            zoneObject.AddComponent<SphereCollider>().isTrigger = true;
            var zone = zoneObject.AddComponent<ExtractionZone>();
            var lit = new GameObject("Lit");
            lit.transform.SetParent(root.transform, false);
            var markerObject = new GameObject("Marker");
            markerObject.transform.SetParent(lit.transform, false);
            var body = root.AddComponent<FindStationBody>();
            body.Wire(zone, lit, markerObject.AddComponent<MeshRenderer>());
            var placed = new Station(body);
            placed.Reset(1f, null, position);
            stations.Add(placed);
        }
#endif

        private void ClearStations()
        {
            foreach (var station in stations)
            {
                station.Zone.Disarm();
                station.Unmark();
            }
            stations.Clear();
            foreach (var copy in copies)
            {
                copy.SetActive(false);
                Destroy(copy);
            }
            copies.Clear();
        }

        /// <summary>One placed station of the sector's set, with its own supply.</summary>
        public sealed class Station
        {
            private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
            private static readonly MaterialPropertyBlock Tint = new();

            internal readonly GameObject Body;
            internal readonly ExtractionZone Zone;
            internal readonly GameObject Lit;
            internal readonly Renderer Marker;
            internal readonly StationModel Model;
            internal bool HasArrived;
            internal bool Inside;
            internal bool Closed { get; private set; }
            private FindMarker find;
            private float openSpan;

            internal Station(FindStationBody body)
            {
                Body = body.gameObject;
                Zone = body.Zone;
                Lit = body.Lit;
                Marker = body.Marker;
                Model = body.Model;
            }

            /// <summary>What the station has left to give, in its kind's unit.</summary>
            public float SupplyLeft { get; private set; }

            /// <summary>The station's supply is gone.</summary>
            public bool Spent => SupplyLeft <= 0f;

            /// <summary>The point picked at setup; the body moves there when it shows.</summary>
            public Vector3 Position { get; private set; }

            internal void Reset(float supply, Ship hero, Vector3 position)
            {
                Position = position;
                SupplyLeft = supply;
                HasArrived = false;
                Inside = false;
                Closed = false;
                Zone.BindPlayer(hero ? hero.Body : null);
                Zone.Disarm();
                Body.SetActive(false);
                Lit.SetActive(true);
            }

            internal void Show(FindMarker find)
            {
                Body.transform.position = Position;
                Body.SetActive(true);
                LightUp(find);
            }

            internal void Reopen(FindMarker find)
            {
                Closed = false;
                LightUp(find);
            }

            internal void Draw(float amount)
            {
                SupplyLeft -= amount;
                if (Spent) GoDark();
            }

            internal void GoDark()
            {
                SupplyLeft = 0f;
                Extinguish();
            }

            internal void Close()
            {
                Extinguish();
                Closed = true;
            }

            private void LightUp(FindMarker find)
            {
                Zone.Arm();
                Lit.SetActive(true);
                this.find = find;
                openSpan = 0f;
                Tint.SetColor(BaseColor, find.Colour);
                Marker.SetPropertyBlock(Tint);
            }

            // The longest closing time seen this opening is the full ring.
            internal void Drain(float secondsLeft)
            {
                if (float.IsPositiveInfinity(secondsLeft))
                {
                    openSpan = 0f;
                    find.Fill = null;
                    return;
                }
                openSpan = Mathf.Max(openSpan, secondsLeft);
                find.Fill = openSpan > 0f ? secondsLeft / openSpan : 0f;
            }

            private void Extinguish()
            {
                Zone.Disarm();
                Lit.SetActive(false);
                Unmark();
                Inside = false;
            }

            internal void Want(bool wanted)
            {
                if (find != null) find.Wanted = wanted;
            }

            internal void Unmark()
            {
                find?.Close();
                find = null;
            }
        }

#if UNITY_EDITOR
        protected void ConfigurePlacement(float distance, SectorHunt hunt, float spacing, params FindStation[] spacedFrom)
        {
            this.hunt = hunt;
            this.spacing = spacing;
            this.spacedFrom = spacedFrom;
            distanceMin = distanceMax = distance;
        }
#endif
    }
}
