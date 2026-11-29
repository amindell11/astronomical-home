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
        // A discrete shape swap jumps far in one tick; treat speeds above this as a teleport, not motion.
        private const float MaxContinuousLocalSpeed = 80f;

        private readonly Formation frame;
        private Vector2 local;
        private Vector2 localVel;
        private float localStamp = float.NaN;

        internal FormationStation(Formation frame, Vector2 local)
        {
            if (frame == null)
                throw new ArgumentNullException(nameof(frame));
            this.frame = frame;
            this.local = local;
        }

        internal void MoveTo(Vector2 local)
        {
            this.local = local;
            localVel = Vector2.zero;
            localStamp = float.NaN;
        }

        internal void MoveTo(Vector2 nextLocal, float now)
        {
            if (!float.IsNaN(localStamp))
            {
                var dt = now - localStamp;
                if (dt <= 1e-5f)
                {
                    local = nextLocal;
                    return;
                }

                var delta = nextLocal - local;
                var speed = delta.magnitude / dt;
                localVel = speed <= MaxContinuousLocalSpeed ? delta / dt : Vector2.zero;
            }
            else
            {
                localVel = Vector2.zero;
            }

            local = nextLocal;
            localStamp = now;
        }

        internal ReferentSnapshot Snapshot(float now)
        {
            var at = frame.ToWorld(local, now);
            var velocity = frame.VelocityAt(local, localVel, now);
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
