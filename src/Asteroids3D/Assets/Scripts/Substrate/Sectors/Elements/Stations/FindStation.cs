using System;
using System.Collections;
using System.Collections.Generic;
using Objectives;
using Ships;
using Substrate.Sectors.Elements.Hunt;
using Substrate.Sectors.Elements.Stations.Visual;
using Substrate.Services.Objectives;
using Substrate.Sessions;
using UnityEngine;

namespace Substrate.Sectors.Elements.Stations
{
    /// <summary>
    /// A sector's stations of one kind: the authored body plus copies of it, as many as the kind asks for. At
    /// setup stations use distinct authored sites or random points spaced from stations placed first.
    /// The asteroid field leaves a clearing around each point; the point also determines the palette of its
    /// dressed model. A station shows on the first tick its kind offers it, marked as a find, until it closes:
    /// when its supply is spent, or when the kind stops offering it, by default at the sector's hunt release.
    /// Closing spends the supply unless the kind keeps it and opens again. A sector with no hunt keeps them
    /// live. The arrival events are plain C#, raised once per station on its first arrival. A kind supplies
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
        [Tooltip("Random points tried; the last one tried is used when none is spaced.")]
        [SerializeField, Min(1)] private int placementAttempts = 8;
        [Tooltip("Flight-plane offsets (world units) from the player start. An empty list uses random ring placement. Otherwise, randomly draw sites without replacement, ignoring the ring and spacing settings. List at least as many sites as pacing requests. Extra sites allow different layouts between visits.")]
        [SerializeField] private Vector2[] authoredOffsets = { };

        private readonly List<Station> stations = new();
        private readonly List<GameObject> copies = new();
        private Ship hero;
        private IObjectiveService objectives;

        /// <summary>The hero reached a station for the first time: station kind.</summary>
        public event Action<StationKind> Arrived;

        /// <summary>The hero claimed a find, on its first arrival: station kind.</summary>
        public event Action<StationKind> FindClaimed;

        public abstract StationKind Kind { get; }

        public IReadOnlyList<Station> Stations => stations;

        public float ClearRadius => clearRadius;

        protected abstract int StationsPerSector { get; }

        /// <summary>What each station holds to give when it is placed.</summary>
        protected abstract float Supply { get; }

        /// <summary>The hero flew into a live station this tick, the first time or back again, before its visit.</summary>
        protected virtual void Enter(Station station) { }

        /// <summary>The hero sits in a live station this tick, after its arrival events.</summary>
        protected abstract void Visit(Station station, Ship hero, float deltaTime);

        /// <summary>Every shown station each tick, dark ones too, after any closing or reopening.</summary>
        protected virtual void Watch(Station station, float deltaTime) { }

        protected void CheckPlacement(DealtSector dealt, int count)
        {
            if (count > 0)
                _ = DressOf(dealt.Layout);
            if (authoredOffsets.Length > 0 && authoredOffsets.Length < count)
                throw new InvalidOperationException(
                    $"{GetType().Name} on '{name}' in sector '{dealt.Layout.name}': pacing requests {count} stations of kind {Kind}, but the authored site count is {authoredOffsets.Length}.");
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

        protected bool HuntLive => hunt && hunt.isActiveAndEnabled;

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

            hero = ctx.Hero;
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
            var sites = DrawSites(StationsPerSector);
            for (var i = 0; i < StationsPerSector; i++)
            {
                var station = i == 0 ? new Station(body) : Copy();
                var point = sites == null
                    ? SpacedPoint.Around(ctx.Sector.StartPoint, distanceMin, distanceMax, placementAttempts, taken, spacing)
                    : GamePlane.PlanePointToWorld(ctx.Sector.StartPoint + sites[i]);
                taken.Add(point);
                station.Reset(Supply, hero, point);
                station.Model.Wear(dress.PaletteAt(point));
                stations.Add(station);
            }
            yield break;
        }

        // Shuffle a copy to preserve authored offsets between visits.
        private Vector2[] DrawSites(int count)
        {
            if (authoredOffsets.Length == 0) return null;
            var sites = (Vector2[])authoredOffsets.Clone();
            for (var i = 0; i < count; i++)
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

                var entered = station.Zone.IsPlayerInZone && !station.Inside;
                station.Inside = station.Zone.IsPlayerInZone;
                if (!station.Inside) continue;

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
            objectives.MarkFind(station.Body.transform, icon, FindColours.Of(Kind));

        private Station Copy()
        {
            var copy = Instantiate(body, body.transform.parent);
            copies.Add(copy.gameObject);
            return new Station(copy);
        }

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
                Tint.SetColor(BaseColor, find.Colour);
                Marker.SetPropertyBlock(Tint);
            }

            private void Extinguish()
            {
                Zone.Disarm();
                Lit.SetActive(false);
                Unmark();
                Inside = false;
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
