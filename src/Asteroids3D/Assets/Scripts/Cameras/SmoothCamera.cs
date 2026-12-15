using UnityEngine;
using Substrate;

namespace Cameras
{
    [RequireComponent(typeof(Camera))]
    public abstract class SmoothCamera : MonoBehaviour
    {
        [Header("Movement")]
        [SerializeField]
        protected Vector3 offset = new Vector3(0, 0, -10f); // Offset in GamePlane basis (x=Right, y=Forward, z=Normal)

        [SerializeField, Min(0f)]
        protected float smoothTime = 0.15f;

        [Header("Zoom (Orthographic Size)")]
        [Tooltip("World units of clear space kept between fighting ships and the screen edge. Raising it zooms a fight out further; lowering it lets ships sit closer to the edge. Usually 2 to 8.")]
        [SerializeField] protected float padding = 2f;

        protected Vector3 dampVelocity;
        protected float zoomVelocity;

        public Camera Cam { get; private set; }
        public Vector3 Velocity { get; private set; }

        protected virtual void Awake()
        {
            Cam = GetComponent<Camera>();
            Cam.orthographic = true;
        }
    
        private void Update() => Step(Time.unscaledDeltaTime);

        public virtual void Step(float seconds)
        {
            ComputeDesiredCameraState(seconds, out var desiredCenter, out var desiredSize);
            Vector3? desiredPos = desiredCenter.HasValue ? ComputeWorldPosition(desiredCenter.Value) : null;
            ApplySmoothMovement(desiredPos, desiredSize, seconds);
            ApplyCameraOrientation();
        }

        protected abstract void ComputeDesiredCameraState(float seconds,
            out Vector2? desiredCenter, out float? desiredSize);

        // A subclass that already shaped the size's motion takes it as given, unsmoothed.
        protected virtual bool SizeIsShaped => false;

        protected Vector3 ComputeWorldPosition(Vector2 center2D)
        {
            var worldCenter = GamePlane.PlanePointToWorld(center2D);
            var worldOffset = GamePlane.Right * offset.x 
                              + GamePlane.Forward * offset.y 
                              + GamePlane.Normal * offset.z;
            return worldCenter + worldOffset;
        }

        private void ApplySmoothMovement(Vector3? desiredPos, float? desiredSize, float seconds)
        {
            if (desiredPos.HasValue)
            {
                transform.position = Vector3.SmoothDamp(
                    transform.position, desiredPos.Value, ref dampVelocity, smoothTime,
                    float.PositiveInfinity, seconds);
                Velocity = dampVelocity;
            }
            else
            {
                // Holds still; dampVelocity keeps its stale value.
                Velocity = Vector3.zero;
            }

            if (desiredSize.HasValue && !SizeIsShaped)
            {
                Cam.orthographicSize = Mathf.SmoothDamp(
                    Cam.orthographicSize, desiredSize.Value, ref zoomVelocity, smoothTime,
                    float.PositiveInfinity, seconds);
            }
            else if (desiredSize.HasValue)
            {
                Cam.orthographicSize = desiredSize.Value;
                zoomVelocity = 0f;
            }
        }


        private void ApplyCameraOrientation()
        {
            transform.rotation = Quaternion.LookRotation(GamePlane.Normal, GamePlane.Forward);
        }
    }
}
