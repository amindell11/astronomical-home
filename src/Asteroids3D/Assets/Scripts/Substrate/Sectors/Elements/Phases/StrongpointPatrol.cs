using System;
using AI;
using AI.Pilots;
using Damage;
using Ships;
using Substrate.Sectors.Elements.Hunt;
using UnityEngine;

namespace Substrate.Sectors.Elements.Phases
{
    internal sealed class StrongpointPatrol : IDisposable
    {
        private enum State { Patrolling, Defending, Avenging }

        private const float Leash = 85f;
        private const float HardLeash = 110f;
        private const float DefenseSightTimeout = 3.5f;
        private const float RevengeSightTimeout = 4.5f;
        private const float PatrolSpeedFraction = .55f;
        private const float WaypointArrival = 4f;

        private readonly int site;
        private readonly Vector2 center;
        private readonly Vector2[] route;
        private readonly Ship[] ships;
        private readonly Ship hero;
        private readonly SectorHunt sight;
        private readonly PatrolSightWedge[] wedges;
        private readonly float spread;
        private readonly Func<bool> frozen;
        private readonly Action<Ship> alerted;
        private readonly Action cleared;
        private State state;
        private bool hasAlerted;
        private int waypoint = 1;
        private int leaderIndex = -1;
        private float lastNow;
        private float lastSeenAt;

        internal StrongpointPylon Pylon { get; }

        internal StrongpointPatrol(int site, Vector2 center, Vector2[] route, StrongpointPylon pylon,
            Ship[] ships, Ship hero, SectorHunt sight, bool presentationEnabled, float spread,
            Func<bool> frozen, Action<Ship> alerted, Action cleared)
        {
            this.site = site;
            this.center = center;
            this.route = route;
            Pylon = pylon;
            this.ships = ships;
            this.hero = hero;
            this.sight = sight;
            this.spread = spread;
            this.frozen = frozen;
            this.alerted = alerted;
            this.cleared = cleared;
            lastNow = Time.time;
            if (presentationEnabled) wedges = new PatrolSightWedge[ships.Length];

            Pylon.Damaged += OnPylonDamaged;
            Pylon.Destroyed += OnPylonDestroyed;
            foreach (var ship in ships) ship.Damage.OnDamaged += OnShipDamaged;
            BeginPatrol();
        }

        internal static Vector2[] Route(int site, Vector2 center, Vector2 start)
        {
            var bearing = (center - start).normalized;
            var across = new Vector2(-bearing.y, bearing.x);
            if (site == 1)
            {
                var bypass = center + 11f * bearing;
                return new[] { center - 20f * across, bypass, center + 20f * across, bypass };
            }

            var points = new Vector2[8];
            for (var i = 0; i < points.Length; i++)
            {
                var angle = i * (2f * Mathf.PI / points.Length);
                points[i] = center + 18f * (-bearing * Mathf.Cos(angle) + across * Mathf.Sin(angle));
            }
            return points;
        }

        internal static Vector2 EscortOffset(int site, Vector2 heading, int index, float spread)
        {
            var side = new Vector2(-heading.y, heading.x) * (index == 0 ? -spread : spread);
            return site == 0 ? side - heading * spread : side;
        }

        internal void Tick(float now)
        {
            lastNow = now;
            PruneDeadWedges();
            var leader = Array.FindIndex(ships, IsLive);
            if (leader < 0) return;

            if (state == State.Defending && BeyondHardLeash)
            {
                BeginPatrol();
                return;
            }

            var seesHero = false;
            foreach (var ship in ships)
            {
                if (!IsLive(ship) || !sight.Sees(ship, hero)) continue;
                seesHero = true;
                break;
            }

            if (seesHero)
            {
                lastSeenAt = now;
                if (state == State.Patrolling) Alert(now);
            }
            else if (state == State.Avenging)
            {
                if (hero.Lock.IsConcealed || now - lastSeenAt >= RevengeSightTimeout) BeginPatrol();
            }
            else if (state == State.Defending)
            {
                var distance = (GamePlane.WorldPointToPlane(hero.transform.position) - center).sqrMagnitude;
                if (distance > Leash * Leash && now - lastSeenAt >= DefenseSightTimeout)
                    BeginPatrol();
            }

            if (state == State.Patrolling) FlyRoute(leader);
        }

        private void OnShipDamaged(AppliedDamage hit) => AlertFromHit(hit.Info);

        private void OnPylonDamaged(DamageInfo hit)
        {
            if (!Pylon.IsDestroyed) AlertFromHit(hit);
        }

        private void AlertFromHit(DamageInfo hit)
        {
            if (hero && !frozen() && (hit.Attacker == hero || hit.AttackerId == hero.Id)) Alert(lastNow);
        }

        private void OnPylonDestroyed()
        {
            if (hero && !frozen()) BeginCombat(State.Avenging, lastNow);
            cleared();
        }

        private bool BeyondHardLeash =>
            (GamePlane.WorldPointToPlane(hero.transform.position) - center).sqrMagnitude > HardLeash * HardLeash;

        private void Alert(float now)
        {
            if (state != State.Patrolling || BeyondHardLeash) return;
            BeginCombat(State.Defending, now);
        }

        private void BeginCombat(State next, float now)
        {
            var leader = Array.Find(ships, IsLive);
            if (!leader) return;
            state = next;
            lastSeenAt = now;
            for (var i = 0; i < ships.Length; i++)
            {
                var ship = ships[i];
                if (!IsLive(ship)) continue;
                var flight = (AIFlight)ship.Flight;
                ((Pilot)flight.Brain).ClearSteer();
                flight.Scout.Unaware = false;
                if (wedges != null && wedges[i]) wedges[i].gameObject.SetActive(false);
                flight.HuntBySight(hero);
            }

            if (hasAlerted) return;
            hasAlerted = true;
            alerted(leader);
        }

        private void BeginPatrol()
        {
            state = State.Patrolling;
            for (var i = 0; i < ships.Length; i++)
            {
                var ship = ships[i];
                if (!IsLive(ship)) continue;
                var flight = (AIFlight)ship.Flight;
                flight.DropTarget();
                flight.Scout.Unaware = true;
                if (wedges == null) continue;
                if (!wedges[i]) wedges[i] = sight.SpawnWedge(ship);
                wedges[i].gameObject.SetActive(true);
            }

            var leader = Array.FindIndex(ships, IsLive);
            if (leader >= 0) FlyRoute(leader);
        }

        private void FlyRoute(int leader)
        {
            var ship = ships[leader];
            var here = ship.Kinematics.pos;
            if (leaderIndex != leader)
            {
                if (leaderIndex >= 0)
                {
                    waypoint = 0;
                    for (var i = 1; i < route.Length; i++)
                        if ((route[i] - here).sqrMagnitude < (route[waypoint] - here).sqrMagnitude)
                            waypoint = i;
                }
                leaderIndex = leader;
            }
            if ((route[waypoint] - here).sqrMagnitude <= WaypointArrival * WaypointArrival)
                waypoint = (waypoint + 1) % route.Length;

            var speed = PatrolSpeedFraction * ship.MaxSpeed;
            Steer(ship, route[waypoint], speed);
            var heading = GamePlane.WorldDirToPlane(ship.transform.up).normalized;
            var escort = 0;
            for (var i = leader + 1; i < ships.Length; i++)
            {
                var wing = ships[i];
                if (!IsLive(wing)) continue;
                var point = here + EscortOffset(site, heading, escort++, spread);
                Steer(wing, point, Mathf.Min(speed, wing.MaxSpeed * PatrolSpeedFraction));
            }
        }

        private static void Steer(Ship ship, Vector2 point, float speed) =>
            ((Pilot)((AIFlight)ship.Flight).Brain).SteerTo(point, speed);

        private static bool IsLive(Ship ship) => ship && ship.gameObject.activeInHierarchy;

        private void PruneDeadWedges()
        {
            if (wedges == null) return;
            for (var i = 0; i < ships.Length; i++)
                if (!IsLive(ships[i])) DestroyWedge(i);
        }

        private void DestroyWedge(int index)
        {
            if (wedges == null || !wedges[index]) return;
            var wedge = wedges[index].gameObject;
            wedges[index] = null;
            if (Application.isPlaying) UnityEngine.Object.Destroy(wedge);
            else UnityEngine.Object.DestroyImmediate(wedge);
        }

        public void Dispose()
        {
            for (var i = 0; i < ships.Length; i++)
            {
                if (ships[i]) ships[i].Damage.OnDamaged -= OnShipDamaged;
                DestroyWedge(i);
            }
            if (!Pylon) return;
            Pylon.Damaged -= OnPylonDamaged;
            Pylon.Destroyed -= OnPylonDestroyed;
            Pylon.Remove();
        }
    }
}
