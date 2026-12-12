using System;
using UnityEngine;

namespace Ships.Visuals
{
    [Serializable]
    public struct RcsNozzleFit
    {
        [Tooltip("Wing bone this jet rides, so it follows the wing as it moves. Empty keeps the jet on its socket.")]
        public Transform ridesOn;

        [Tooltip("Where the jet sits on the bone it rides, in that bone's space.")]
        public Vector3 ridePosition;

        [Tooltip("How the jet is turned on the bone it rides, in that bone's space. Its +Y is the push.")]
        public Quaternion rideRotation;

        [Tooltip("Metres down a roll jet's axis from its socket to where it leaves the visible hull. " +
                 "Baked by Tools/Ships/Rebake RCS start points; other jets ignore it.")]
        public float startDepth;
    }
}
