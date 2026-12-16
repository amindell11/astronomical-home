using System;
using System.Collections.Generic;
using Asteroids;
using Balance;
using Combat.Projectiles;
using Damage;
using Ships;
using Ships.Damage;
using Ships.Registry;
using Substrate;
using UnityEngine;
using Utils;
using Combat.Weapons.Conditions;
using Combat.Weapons.Mods;
using Substrate.Services.Projectiles;

namespace Combat.Weapons.Arsenal
{
    /// <summary>Ballistic autocannon: magazine-fed (<see cref="Rounds"/>), no heat, laser-class straight-line slugs.</summary>
    public class Rippers : WeaponBase<Laser>
    {
        [Tooltip("Full width in degrees of the planar cone each slug may deviate within.")]
        [Stat, SerializeField, Range(0f, 45f)] private float spreadDegrees;

        [Header("AI Firing")]
        [Tooltip("Max distance at which an AI gunner will open fire.")]
        [Stat, SerializeField, Min(0f)] private float fireDistance = 18f;
        [Tooltip("Max aim error (degrees) at which an AI gunner will open fire.")]
        [Stat, SerializeField, Range(0f, 180f)] private float fireAngleTolerance = 6f;

        [Header("Suppression")]
        [SerializeField] private WeaponBehaviourMod suppression;
        [Tooltip("With Suppression held: this many hits on one ship inside the window suppress it.")]
        [Stat, SerializeField, Min(1)] private int suppressionHits = 5;
        [Tooltip("With Suppression held: seconds the last hits must all land within.")]
        [Stat, SerializeField, Min(0f)] private float suppressionWindow = 0.5f;
        [Tooltip("With Suppression held: seconds each steady hit keeps the target slowed and off its keystone.")]
        [Stat, SerializeField, Min(0.01f)] private float suppressionHold = 0.4f;

        [Header("Plasma Loom")]
        [Tooltip("Behaviour key that swaps each slug for a slow, oversized drifting plasma bubble.")]
        [SerializeField] private WeaponBehaviourMod plasmaLoom;
        [Tooltip("Pooled bubble fired in place of a slug while Plasma Loom is held.")]
        [Stat, SerializeField] private PlasmaBubble plasmaBubblePrefab;

        [Header("Arc Web")]
        [Tooltip("Behaviour key that makes hits stick charged nodes to ships and rocks that arc lightning between nearby pairs.")]
        [SerializeField] private WeaponBehaviourMod arcWeb;
        [Tooltip("Pooled charged node stuck to each ship or asteroid an Arc Web shot hits.")]
        [SerializeField] private ArcWebNode arcWebNodePrefab;
        [Tooltip("Seconds a node stays charged after its last hit; hitting the same target again restarts it. Longer lets you string webs across a wider fight.")]
        [Stat, SerializeField, Min(0.1f)] private float arcNodeDuration = 4f;
        [Tooltip("Most live nodes this gun keeps at once; the oldest drops when a new target is tagged. More nodes means more pairs and far more lightning.")]
        [Stat, SerializeField, Min(2)] private int arcMaxNodes = 6;
        [Tooltip("Furthest two nodes can be apart, in metres, and still arc. Larger links targets across more of the screen.")]
        [Stat, SerializeField, Min(0.5f)] private float arcMaxRange = 15f;
        [Tooltip("Damage per second each arc deals to both enemy ships it links, before damage mods.")]
        [Stat, SerializeField, Min(0f)] private float arcDps = 18f;
        [Tooltip("Damage per second to any other enemy ship crossing an arc between two nodes, before damage mods.")]
        [Stat, SerializeField, Min(0f)] private float arcBeamDps = 28f;
        [Tooltip("Half-thickness in metres of the lightning fence that catches crossing ships. Larger makes the fence easier to fly into.")]
        [Stat, SerializeField, Min(0.05f)] private float arcBeamRadius = 0.75f;

        private struct LiveNode
        {
            public ArcWebNode Node;
            public int Serial;
            public bool Valid => Node && Node.gameObject.activeSelf && Node.Serial == Serial;
        }

        private readonly List<LiveNode> arcNodes = new();
        private readonly List<(ArcWebNode from, ArcWebNode to)> arcLinks = new();
        private readonly HashSet<DamageController> arcCrossed = new();
        private Collider[] arcBuffer = new Collider[32];
        private Action<Vector3, IDamageable> arcHit;
        private IProjectileService arcProjectiles;

        [Header("Conditions")]
        [Stat, SerializeField] private Rounds rounds;
        [Stat, SerializeField] private Cooldown cooldown;

        private SuppressingFire suppressing;
        private System.Random spreadRandom = new(0);

        public override FirePattern FirePattern => FirePattern.Alternating;
        public override float ProjectileSpeed => projectilePrefab.LaserSpeed;
        public override float FireRange => fireDistance;
        public Rounds Rounds => rounds;
        protected override WeaponCondition[] AuthoredConditions => new WeaponCondition[] { rounds, cooldown };
        public float Damage => projectilePrefab.Damage;
        public float SpreadDegrees => spreadDegrees;
        public float? ShotsPerSecond =>
            cooldown && cooldown.SecondsBetweenShots > 0f ? 1f / cooldown.SecondsBetweenShots : (float?)null;

        protected override void Awake()
        {
            base.Awake();
            if (!rounds) rounds = GetComponent<Rounds>();
            if (!cooldown) cooldown = GetComponent<Cooldown>();
            suppressing = new SuppressingFire(suppressionHits, suppressionWindow, suppressionHold);
            arcHit = OnArcWebHit;
            if (plasmaBubblePrefab) SimplePool<PlasmaBubble>.Warm(plasmaBubblePrefab);
            if (arcWebNodePrefab) SimplePool<ArcWebNode>.Warm(arcWebNodePrefab);
        }

        private void OnDisable() => ReleaseArcNodes();

        public override ProjectileBase Fire(Vector3 targetPoint, IProjectileService projectiles)
        {
            if (projectiles == null) throw new ArgumentNullException(nameof(projectiles));
            if (!TrySpendFireConditions()) return null;

            arcProjectiles = projectiles;
            var yaw = ((float)spreadRandom.NextDouble() - 0.5f) * spreadDegrees;
            ProjectileBase shot;
            if (plasmaLoom && Behaviours.Holds(plasmaLoom))
            {
                var bubble = Ready(plasmaBubblePrefab, Muzzles[0], targetPoint, projectiles, yaw, 1f, out var direction);
                HookArcWeb(bubble);
                bubble.Launch(direction, targetPoint);
                shot = bubble;
            }
            else
                shot = Launch(Muzzles[0], targetPoint, projectiles, yaw);
            InvokeOnFire();
            return shot;
        }

        public override void Reset()
        {
            base.Reset();
            spreadRandom = new System.Random(0);
            ReleaseArcNodes();
        }

        public int ArcNodeCount => arcNodes.Count;
        public int ArcLinkCount => arcLinks.Count;
        public int ArcMaxLinks => arcMaxNodes * (arcMaxNodes - 1) / 2;

        public void ArcLink(int index, out Vector3 from, out Vector3 to)
        {
            var link = arcLinks[index];
            from = link.from.Position;
            to = link.to.Position;
        }

        private void HookArcWeb(ProjectileBase shot)
        {
            if (!arcWeb || !Behaviours.Holds(arcWeb)) return;
            Action unhook = null;
            unhook = () =>
            {
                shot.Hit -= arcHit;
                shot.ReturnedToPool -= unhook;
            };
            shot.Hit += arcHit;
            shot.ReturnedToPool += unhook;
        }

        private void OnArcWebHit(Vector3 point, IDamageable target)
        {
            if (!isActiveAndEnabled) return;
            var hull = target as DamageController;
            var rock = target as AsteroidDamage;
            Ship ship = null;
            if (hull)
            {
                ship = hull.Ship;
                var attacker = shooter as Ship;
                if (!ship || ship == attacker || (attacker && attacker.teamNumber == ship.teamNumber)) return;
                if (hull.BlocksHitEffect(ArcHit(0f, point))) return;
            }
            else if (!rock) return;

            var anchor = ship ? ship.transform : rock.transform;
            PruneArcNodes();
            foreach (var live in arcNodes)
                if (live.Node.Anchor == anchor)
                {
                    live.Node.Refresh(point);
                    return;
                }

            if (arcNodes.Count >= arcMaxNodes)
            {
                var oldest = arcNodes[0].Node;
                arcNodes.RemoveAt(0);
                oldest.ReturnToPoolImmediate();
            }
            var node = SimplePool<ArcWebNode>.Get(arcWebNodePrefab, point, GamePlane.Rotation);
            node.Attach(ship, ship ? null : rock, point, arcNodeDuration);
            arcProjectiles.Register(node, node.ReturnToPoolImmediate);
            arcNodes.Add(new LiveNode { Node = node, Serial = node.Serial });
        }

        private void FixedUpdate()
        {
            arcLinks.Clear();
            if (arcNodes.Count == 0) return;
            var dt = Time.fixedDeltaTime;
            foreach (var live in arcNodes)
                if (live.Valid) live.Node.Tick(dt);
            PruneArcNodes();

            for (var a = 0; a < arcNodes.Count; a++)
            for (var b = a + 1; b < arcNodes.Count; b++)
            {
                var from = arcNodes[a].Node;
                var to = arcNodes[b].Node;
                if (Vector3.Distance(from.Position, to.Position) > arcMaxRange) continue;
                arcLinks.Add((from, to));
                Shock(from.TargetShip, arcDps * BaseShotDamageFactor * dt, from.Position);
                Shock(to.TargetShip, arcDps * BaseShotDamageFactor * dt, to.Position);
                Fence(from, to, arcBeamDps * BaseShotDamageFactor * dt);
            }
        }

        private void Fence(ArcWebNode from, ArcWebNode to, float amount)
        {
            var mask = LayerIds.Mask(LayerIds.Ship);
            var count = Physics.OverlapCapsuleNonAlloc(from.Position, to.Position, arcBeamRadius, arcBuffer, mask, QueryTriggerInteraction.Collide);
            while (count == arcBuffer.Length)
            {
                Array.Resize(ref arcBuffer, arcBuffer.Length * 2);
                count = Physics.OverlapCapsuleNonAlloc(from.Position, to.Position, arcBeamRadius, arcBuffer, mask, QueryTriggerInteraction.Collide);
            }

            arcCrossed.Clear();
            for (var i = 0; i < count; i++)
            {
                if (!DamageableColliders.TryGet(arcBuffer[i], out var target)) continue;
                var hull = target as DamageController;
                if (!hull || !hull.Ship || hull.Ship == from.TargetShip || hull.Ship == to.TargetShip || !arcCrossed.Add(hull)) continue;
                Shock(hull.Ship, amount, arcBuffer[i].ClosestPoint(from.Position));
            }
        }

        private void Shock(Ship target, float amount, Vector3 point)
        {
            if (!target || !target.Damage) return;
            var attacker = shooter as Ship;
            if (target == attacker || (attacker && attacker.teamNumber == target.teamNumber)) return;
            target.Damage.TakeDamage(ArcHit(amount, point));
        }

        private DamageInfo ArcHit(float amount, Vector3 point)
        {
            var attacker = shooter as Ship;
            return new DamageInfo(amount, DamageKind.Laser, shooter?.Id ?? ShipId.Invalid, 0f, Vector3.zero, point,
                attacker: attacker ? attacker : null);
        }

        private void PruneArcNodes()
        {
            for (var i = arcNodes.Count - 1; i >= 0; i--)
            {
                var live = arcNodes[i];
                if (live.Valid && live.Node.Live) continue;
                arcNodes.RemoveAt(i);
                if (live.Valid) live.Node.ReturnToPoolImmediate();
            }
        }

        private void ReleaseArcNodes()
        {
            for (var i = arcNodes.Count - 1; i >= 0; i--)
                if (arcNodes[i].Valid) arcNodes[i].Node.ReturnToPoolImmediate();
            arcNodes.Clear();
            arcLinks.Clear();
        }

        protected override void Prime(Laser slug)
        {
            if (Behaviours.Holds(suppression)) slug.Suppress(suppressing);
            HookArcWeb(slug);
        }

        public override bool InEnvelope(in TargetingContext context) =>
            context.Within(fireDistance, fireAngleTolerance);

        public override bool HoldTrigger(TargetingContext context) =>
            Rounds && Rounds.CanFire() && InEnvelope(in context);

        internal float BaseDamage => Damage * BaseShotDamageFactor;
        internal float FireAngleTolerance => fireAngleTolerance;
        internal Cooldown CooldownCondition => cooldown;
    }
}
