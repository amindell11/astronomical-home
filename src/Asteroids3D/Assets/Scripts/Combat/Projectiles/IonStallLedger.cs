using System;
using System.Collections.Generic;
using Damage;
using Ships;
using Ships.Damage;
using Ships.Presentation;
using Ships.Status;
using UnityEngine;

namespace Combat.Projectiles
{
    /// <summary>
    /// The once-per-mine rule: each ship is stalled once, so the blast, the field and the virus
    /// compose with no special case. It also counts the open blast and field, so the virus
    /// knows when nothing more can catch a ship. It carries the mine's team and fizzle time,
    /// so the blast and field kill enemy ordnance.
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

        public static bool TryEnemyOrdnance(Collider collider, int team, out ProjectileBase ordnance)
        {
            ordnance = DamageableColliders.TryGet(collider, out var owner) ? owner as ProjectileBase : null;
            if (!ordnance || ordnance.Dead)
            {
                ordnance = null;
                return false;
            }

            var shooter = ordnance.Shooter as Ship;
            // A shooter that is not a ship, or is gone, counts as an enemy.
            return !shooter || shooter.teamNumber != team;
        }

        public void Kill(ProjectileBase ordnance) => ordnance.Kill(fizzleSeconds);
    }
}
