using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using AI;
using AI.Navigation.MPC;
using AI.Pilots;
using AI.Scanning;
using Asteroids;
using Combat;
using Combat.Projectiles;
using Combat.Targeting;
using Combat.Weapons;
using Damage;
using NUnit.Framework;
using Ships;
using Substrate;
using Substrate.Sectors.Factions;
using Substrate.Services;
using Substrate.Services.Units;
using Tests.PlayMode.Common;
using UnityEngine;
using UnityEngine.TestTools;
using Utils;
using Random = UnityEngine.Random;

namespace Tests.PlayMode.Tactics
{
    /// <summary>
    /// Counts missile hits on one fighting enemy per faction and rank, in the open and among rocks, for each
    /// evasion variant. A pinned hero launches either blind, as the first study did, or after holding a lock.
    /// One row per missile goes to results/dodge-study/shots.csv, one per ship to fights.csv.
    /// </summary>
    [Category("AI"), LockedPacing]
    public sealed class DodgeStudy : PlayModeWorldFixture
    {
        private const int Shots = 24;
        private const float LockSeconds = 0.85f;
        private const float LockedFightSeconds = 90f;
        private const float RelaunchSeconds = 2f;
        private const float LaunchHold = 0.8f;
        private const float TurretDegreesPerSecond = 180f;

        private static readonly string[] Variants = { "lean", "duck:4:0.75:1", "break:4:0.75:1", "break:4:0.75:3", "break:8:0.75:1" };

        private GameObject unitsHost;
        private UnitService units;
        private Missile prefab;
        private readonly List<GameObject> rocks = new();

        private Ship ship;
        private Ship hero;
        private AIFlight flight;
        private bool aimsHero;
        private string row;

        private int ticks;
        private int solutionTicks;
        private int sightTicks;
        private int shotsFired;
        private float rangeSum;
        private float speedSum;

        private int hits;
        private int launches;

        private sealed class RockField : IObstacleField
        {
            internal DetectedObstacle[] all = Array.Empty<DetectedObstacle>();

            public int QueryObstacles(Vector2 c, float half, DetectedObstacle[] buffer)
            {
                var n = 0;
                foreach (var o in all)
                    if (n < buffer.Length && Mathf.Abs(o.position.x - c.x) <= half + o.radius
                        && Mathf.Abs(o.position.y - c.y) <= half + o.radius)
                        buffer[n++] = o;
                return n;
            }

            public bool AnyObstacleWithin(Vector2 c, float r)
            {
                foreach (var o in all)
                    if (Vector2.Distance(c, o.position) <= r + o.radius) return true;
                return false;
            }
        }

        public override void SetUp()
        {
            base.SetUp();
            unitsHost = new GameObject("DodgeStudyUnits");
            units = unitsHost.AddComponent<UnitService>();
            ShipServices.Compose(units, unitsHost.transform, presentationEnabled: false);
            prefab = TestAssets.Load<Missile>("Assets/Prefabs/Weapons/Projectiles/MissileProjectile.prefab");
        }

        public override void TearDown()
        {
            ClearRocks();
            if (units) units.Clear();
            DestroyTestObject(unitsHost);
            SimplePool<Missile>.Clear();
            base.TearDown();
        }

        // Seed 7 is the first study's layout and pilot seed.
        [UnityTest, Timeout(3600000)]
        public IEnumerator Blind([Values(7, 11, 13)] int seed) => Sweep(seed, locked: false, Variants);

        [UnityTest, Timeout(3600000)]
        public IEnumerator Locked([Values(7, 11, 13)] int seed) => Sweep(seed, locked: true, Variants);

        [UnityTest, Timeout(3600000)]
        public IEnumerator HeldOutBlind([Values(101, 102, 103, 104)] int seed) => Sweep(seed, locked: false, Variants);

        [UnityTest, Timeout(3600000)]
        public IEnumerator HeldOutLocked([Values(101, 102, 103, 104)] int seed) => Sweep(seed, locked: true, Variants);

        [UnityTest, Timeout(3600000)]
        public IEnumerator Trace([Values("off", "cross:8:0.75")] string variant)
        {
            Random.InitState(7);
            ObstacleField.Inner = new RockField();
            aimsHero = true;
            Spawn("Shoal", true);
            Apply(variant);
            for (var t = 0; t < 1500; t++)
            {
                yield return Step();
                if (t % 25 != 0) continue;
                var k = ship.Kinematics;
                var rel = k.pos - hero.Kinematics.pos;
                var h = rel.normalized;
                var nav = flight.Navigator;
                var cfg = nav.config;
                var input = nav.solver.LastCostInput;
                var b = nav.solver.Breakdown(nav.bestSequence, nav.solver.LastWinningAction, nav.solver.LastHorizon);
                Debug.Log(FormattableString.Invariant($"TRACE {variant} t={t * 0.02f:F1} r={rel.magnitude:F1} vr={Vector2.Dot(k.vel, h):F1} vt={k.vel.x * h.y - k.vel.y * h.x:F1} ring={Cost.EffectiveSquadRingRadius(in cfg, in input.actuators):F1} aim={TargetingMath.AngleTo(k, hero.Kinematics.pos):F0} thr={nav.LastResult.thrust:F2} str={nav.LastResult.strafe:F2} key={(ship.Keystone.Ready ? 1 : 0)} squad={b.squad:F1} missile={b.missile:F1} fac={b.facing:F1} obs={b.obstacle:F1} pay={b.actuatorPayoff:F1} tot={b.total:F1}"));
            }
        }

        private IEnumerator Sweep(int seed, bool locked, string[] variants)
        {
            foreach (var faction in new[] { "Shoal", "Bastion", "Veil" })
            foreach (var isRival in new[] { false, true })
            foreach (var rocky in new[] { false, true })
            foreach (var variant in variants)
            {
                Random.InitState(seed);
                units.Clear();
                ClearRocks();
                ObstacleField.Inner = rocky ? LayRocks(seed) : new RockField();
                typeof(UnitService).GetField("nextAgentIndex", BindingFlags.NonPublic | BindingFlags.Instance)
                    .SetValue(units, seed == 7 ? 0 : seed * 16);
                aimsHero = locked;
                Spawn(faction, isRival);
                Apply(variant);
                row = $"{seed},{(locked ? "locked" : "blind")},{faction},{(isRival ? "rival" : "minion")},{(rocky ? "rocks" : "open")},{variant}";

                for (var t = 0; t < 150; t++) yield return Step();
                ResetTally();
                if (locked) yield return LockedFight();
                else yield return BlindVolley();
                WriteFight();
            }
        }

        // "cross:5:0.75" replaces the lean with a missile exposure weight of 5 at 0.75 rad/s; "hide:..." also counts cover.
        private void Apply(string variant)
        {
            var settings = UnityEngine.Object.Instantiate(flight.Navigator.mpcSettings);
            var parts = variant.Split(':');
            settings.wMissileExposure = 0f;
            if (parts.Length >= 3)
            {
                settings.wMissileExposure = float.Parse(parts[1], CultureInfo.InvariantCulture);
                settings.missileCrossRate = float.Parse(parts[2], CultureInfo.InvariantCulture);
                settings.missileCoverCounts = parts[0] == "hide" ? 1 : parts[0] == "duck" ? 2 : parts[0] == "break" ? 3 : 0;
                if (parts.Length > 3) settings.missileInboundScale = float.Parse(parts[3], CultureInfo.InvariantCulture);
            }
            flight.Navigator.mpcSettings = settings;
            flight.Navigator.ResetState();
            typeof(Pilot).GetField("evadeMissiles", BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(flight.GetComponent<Pilot>(), variant == "lean");
        }

        private IEnumerator BlindVolley()
        {
            for (var shot = 0; shot < Shots; shot++)
            {
                var wait = 40 + Random.Range(0, 60);
                for (var t = 0; t < wait; t++) yield return Step();
                yield return Shoot(holdFor: 0f);
            }
        }

        // The player's sensor needs an unbroken sightline to lock, and a fresh lock keeps its missile for a grace period.
        private IEnumerator LockedFight()
        {
            var held = 0f;
            var sinceLaunch = RelaunchSeconds;
            for (var t = 0f; t < LockedFightSeconds; t += Time.fixedDeltaTime)
            {
                yield return Step();
                sinceLaunch += Time.fixedDeltaTime;
                var sees = LineOfSight.IsClear(hero.transform.position, ship.transform.position, TargetingMath.ObstacleMask)
                    && !ship.Lock.IsConcealed
                    && TargetingMath.AngleTo(hero.Kinematics, ship.Kinematics.pos) <= 15f
                    && Vector2.Distance(hero.Kinematics.pos, ship.Kinematics.pos) <= prefab.Reach;
                if (!sees || sinceLaunch < RelaunchSeconds)
                {
                    if (held > 0f) ship.Lock.RaiseReleased();
                    held = 0f;
                    continue;
                }
                held += Time.fixedDeltaTime;
                ship.Lock.RaiseProgress(Mathf.Clamp01(held / LockSeconds));
                if (held < LockSeconds) continue;
                ship.Lock.RaiseAcquired();
                ship.Lock.RaiseReleased();
                var before = ticks;
                yield return Shoot(LaunchHold);
                t += (ticks - before) * Time.fixedDeltaTime;
                held = 0f;
                sinceLaunch = 0f;
            }
        }

        private IEnumerator Shoot(float holdFor)
        {
            launches++;
            var start = ship.Kinematics;
            var to = start.pos - hero.Kinematics.pos;
            var dir = to.normalized;
            var crossing = Mathf.Abs(start.vel.x * dir.y - start.vel.y * dir.x);
            var clear = LineOfSight.IsClear(hero.transform.position, ship.transform.position, TargetingMath.ObstacleMask);
            var dirW = GamePlane.PlaneDirToWorld(dir);
            var missile = UnityEngine.Object.Instantiate(prefab, GamePlane.PlanePointToWorld(hero.Kinematics.pos + dir * 2f),
                Quaternion.LookRotation(GamePlane.Normal, dirW));
            missile.Initialize(hero);
            missile.Launch(dirW, GamePlane.PlanePointToWorld(ship.Kinematics.pos));
            missile.SetTarget(ship, holdFor);

            var outcome = "expired";
            var done = false;
            missile.Hit += (_, target) => outcome = target == ship.Damage ? "hit" : target is Component { gameObject: { layer: var layer } } && layer == LayerIds.Asteroid ? "rock" : "shot";
            missile.OnDetonated += _ => done = true;

            var keyed = false;
            var lostAt = -1f;
            var lostBy = "none";
            var losses = 0;
            var tracked = true;
            var closest = to.magnitude;
            var fired = shotsFired;
            var t = 0f;
            for (; !done && t < 4f; t += Time.fixedDeltaTime)
            {
                yield return Step();
                if (done) break;
                closest = Mathf.Min(closest, Vector2.Distance(missile.Kinematics.pos, ship.Kinematics.pos));
                var tracks = ship.TrackingMissiles.Count > 0;
                if (tracked && !tracks)
                {
                    losses++;
                    if (lostAt < 0f)
                    {
                        lostAt = t;
                        lostBy = ship.Lock.IsConcealed ? "cloak"
                            : TargetingMath.HasLineOfSight(missile.Kinematics, ship.transform.position) ? "cone" : "rock";
                    }
                }
                tracked = tracks;
                keyed |= ship.Keystone && !ship.Keystone.Ready;
            }
            if (outcome == "expired" && t < prefab.MaxLifetime - 0.05f) outcome = "shot";
            if (outcome == "hit") hits++;
            Append("shots.csv",
                "seed,mode,faction,rank,env,variant,shot,range,speed,crossing,clear,outcome,lostBy,lostAt,losses,flight,closest,moved,keyed,fired",
                $"{row},{launches},{to.magnitude:F1},{start.vel.magnitude:F1},{crossing:F1},{(clear ? 1 : 0)},{outcome},{lostBy},{lostAt:F2},{losses},{t:F2},{closest:F1},{Vector2.Distance(start.pos, ship.Kinematics.pos):F1},{(keyed ? 1 : 0)},{shotsFired - fired}");
            DestroyTestObject(missile);
        }

        private WaitForFixedUpdate Step()
        {
            hero.Body.linearVelocity = Vector3.zero;
            hero.transform.position = Vector3.zero;
            if (aimsHero)
            {
                var up = GamePlane.PlaneDirToWorld((ship.Kinematics.pos - hero.Kinematics.pos).normalized);
                hero.transform.rotation = Quaternion.RotateTowards(hero.transform.rotation,
                    Quaternion.LookRotation(GamePlane.Normal, up), TurretDegreesPerSecond * Time.fixedDeltaTime);
                hero.Body.angularVelocity = Vector3.zero;
            }

            ticks++;
            var gunner = flight.Gunner;
            var slot = gunner.weapons.AimSlot;
            if (gunner.HasTarget && gunner.weapons.Sight(slot).InEnvelope(gunner.AimPointFor(slot))) solutionTicks++;
            if (LineOfSight.IsClear(hero.transform.position, ship.transform.position, TargetingMath.ObstacleMask)) sightTicks++;
            rangeSum += Vector2.Distance(hero.Kinematics.pos, ship.Kinematics.pos);
            speedSum += ship.Kinematics.vel.magnitude;
            return new WaitForFixedUpdate();
        }

        private void ResetTally()
        {
            ticks = solutionTicks = sightTicks = shotsFired = hits = launches = 0;
            rangeSum = speedSum = 0f;
        }

        private void Spawn(string faction, bool isRival)
        {
            var f = TestAssets.Load<Faction>($"Assets/Settings/Factions/{faction}.asset");
            var rank = isRival ? f.Rival : f.Minion;
            ship = units.SpawnShip(rank.ship, rank.pilot, 1, GamePlane.PlanePointToWorld(new Vector2(0f, 24f)),
                GamePlane.Rotation, Field, rank.Loadout);
            hero = units.SpawnShip(TestAssets.LoadCrimsonPrefab(), null, 0, Vector3.zero, GamePlane.Rotation, null);
            ship.Damage.AlwaysInvulnerable = true;
            hero.Damage.AlwaysInvulnerable = true;
            flight = (AIFlight)ship.Flight;
            foreach (var slot in flight.Gunner.weapons.Slots)
                flight.Gunner.weapons.Mount(slot).OnFire += () => shotsFired++;
        }

        private RockField LayRocks(int seed)
        {
            var turn = seed == 7 ? 0f : seed * 0.731f;
            var field = new RockField { all = new DetectedObstacle[14] };
            for (var i = 0; i < field.all.Length; i++)
            {
                var a = i * 2.399f + turn;
                var d = 7f + i * 2f;
                var rock = new GameObject("StudyRock") { layer = LayerIds.Asteroid };
                rock.transform.position = GamePlane.PlanePointToWorld(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * d);
                rock.AddComponent<Rigidbody>().isKinematic = true;
                var box = rock.AddComponent<BoxCollider>();
                box.size = new Vector3(3.4f, 3.4f, 4f);
                rock.AddComponent<FixedCover>().Initialize(new CollisionDamageLaw(0f, 0f, 1f));
                rocks.Add(rock);
                field.all[i] = new DetectedObstacle(rock.transform.position, 2f, box, isAsteroid: true);
            }
            Physics.SyncTransforms();
            return field;
        }

        private void ClearRocks()
        {
            foreach (var rock in rocks) DestroyTestObject(rock);
            rocks.Clear();
        }

        private void WriteFight()
        {
            var seconds = ticks * Time.fixedDeltaTime;
            Append("fights.csv", "seed,mode,faction,rank,env,variant,hits,launches,seconds,solution,sight,shotsPerMinute,range,speed",
                $"{row},{hits},{launches},{seconds:F1},{solutionTicks / (float)ticks:F3},{sightTicks / (float)ticks:F3},{shotsFired * 60f / seconds:F1},{rangeSum / ticks:F1},{speedSum / ticks:F1}");
        }

        private static void Append(string file, string header, string line)
        {
            var folder = Path.Combine(Application.dataPath, "../../../results/dodge-study");
            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, file);
            if (!File.Exists(path)) File.WriteAllText(path, header + "\n");
            File.AppendAllText(path, line + "\n");
        }
    }
}
