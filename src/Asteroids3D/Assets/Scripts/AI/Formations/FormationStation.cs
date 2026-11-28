using System;
using AI.Navigation.MPC;
using Unity.Mathematics;
using UnityEngine;

namespace AI.Formations
{
    /// <summary>
    /// A point fixed in a formation: a slot the commander holds through the velocity channel, recomputed each tick.
    /// </summary>
    public sealed class FormationStation
    {
        private readonly Formation frame;
        private Vector2 local;
        internal float gain;

        internal FormationStation(Formation frame, Vector2 local, float gain)
        {
            if (frame == null)
                throw new ArgumentNullException(nameof(frame));
            this.frame = frame;
            this.local = local;
            this.gain = gain;
        }

        internal void MoveTo(Vector2 local, float gain)
        {
            this.local = local;
            this.gain = gain;
        }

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
