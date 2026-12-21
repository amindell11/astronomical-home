using System;
using System.Collections.Generic;
using Damage;
using Ships;
using Ships.Damage;
using Ships.Presentation;
using Ships.Status;
using Substrate;
using UnityEngine;
using Utils;

namespace Combat.Projectiles
{
    /// <summary>
    /// The once-per-mine rule: each ship is stalled once, so the blast, the field and the virus
    /// compose with no special case. It also counts the open blast and field, so the virus
    /// knows when nothing more can catch a ship. It finds the ships in reach for all three, and
    /// kills enemy ordnance for the blast and field with the mine's team and fizzle time.
    /// </summary>
    public sealed class IonStallLedger
    {
        private static readonly Word StalledWord = new("STALLED", StatusTint.Stalled);

        private readonly float stallSeconds;
        private readonly float repeatWindow;
        private readonly float repeatScale;
        private readonly float fizzleSeconds;
        private readonly Ship carrier;
        private readonly List<Ship> caught = new();

        public IonStallLedger(int team, Ship carrier, float stallSeconds, float repeatWindow, float repeatScale,
            float fizzleSeconds)
        {
            Team = team;
            this.carrier = carrier;
            this.stallSeconds = stallSeconds;
            this.repeatWindow = repeatWindow;
            this.repeatScale = repeatScale;
            this.fizzleSeconds = fizzleSeconds;
        }

        // The carrier may die while its blast, field or virus still runs; the team outlives it.
        public int Team { get; }

        public IReadOnlyList<Ship> Caught => caught;

        public int OpenSources { get; private set; }

        public bool TryStall(Ship ship)
        {
            if (caught.Contains(ship)) return false;
            // A blocked ship stays uncaught, so a later sweep can still stall it.
            if (ship.Damage && ship.Damage.TryBlockEffect()) return false;
            ship.Status.ApplyDiminishing(StatusEffect.Stalled, stallSeconds * ship.StallDurationScale, repeatWindow, repeatScale);
            if (carrier) carrier.Words.Raise(StalledWord, ship.transform.position);
            caught.Add(ship);
            return true;
        }

        public void Open() => OpenSources++;

        public void Close()
        {
            if (OpenSources == 0)
                throw new InvalidOperationException("An ion stall ledger closed with nothing open.");
            OpenSources--;
        }

        public static bool TryEnemy(Collider collider, int team, out Ship enemy)
        {
            var hull = DamageableColliders.TryGet(collider, out var owner) ? owner as DamageController : null;
            enemy = hull ? hull.Ship : null;
            return enemy && enemy.teamNumber != team;
        }

        public static Collider[] OverlapShips(Vector3 centre, float radius, out int count) =>
            Overlap(centre, radius, 1 << LayerIds.Ship, QueryTriggerInteraction.Ignore, out count);

        public void KillOrdnance(Vector3 centre, float radius)
        {
            // Ordnance colliders are triggers, so the ship sweep's Ignore would miss them.
            var hits = Overlap(centre, radius, LayerIds.Mask(LayerIds.Projectile, LayerIds.Missile),
                QueryTriggerInteraction.Collide, out var count);
            for (var i = 0; i < count; i++)
            {
                var ordnance = DamageableColliders.TryGet(hits[i], out var owner) ? owner as ProjectileBase : null;
                if (!ordnance || ordnance.Dead) continue;
                var shooter = ordnance.Shooter as Ship;
                // A shooter that is not a ship, or is gone, counts as an enemy.
                if (!shooter || shooter.teamNumber != Team) ordnance.Kill(fizzleSeconds);
            }
        }

        // Regrow until the overlap fits, so a full buffer cannot drop a hit.
        private static Collider[] Overlap(Vector3 centre, float radius, int mask, QueryTriggerInteraction triggers, out int count)
        {
            var buffer = PhysicsBuffers.GetColliderBuffer(64);
            count = Physics.OverlapSphereNonAlloc(centre, radius, buffer, mask, triggers);
            while (count == buffer.Length)
            {
                buffer = PhysicsBuffers.GetColliderBuffer(buffer.Length * 2);
                count = Physics.OverlapSphereNonAlloc(centre, radius, buffer, mask, triggers);
            }
            return buffer;
        }
    }
}
