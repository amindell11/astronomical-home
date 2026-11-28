using System;
using AI.Navigation.MPC;
using Unity.Mathematics;
using UnityEngine;

namespace AI.Formations
{
    /// <summary>
    /// A point fixed in a formation, bound as a referent the solver holds the ship on.
    /// </summary>
    public sealed class FormationStation
    {
        private readonly Formation frame;
        private Vector2 local;

        internal FormationStation(Formation frame, Vector2 local)
        {
            if (frame == null)
                throw new ArgumentNullException(nameof(frame));
            this.frame = frame;
            this.local = local;
        }

        internal void MoveTo(Vector2 local) => this.local = local;

        internal ReferentSnapshot Snapshot(float now)
        {
            var at = frame.ToWorld(local, now);
            var velocity = frame.VelocityAt(local, now);
            return new ReferentSnapshot
            {
                valid = true,
                pos = new float2(at.x, at.y),
                vel = new float2(velocity.x, velocity.y),
                yaw = frame.HeadingAt(now) * Mathf.Deg2Rad,
            };
        }
    }
}
