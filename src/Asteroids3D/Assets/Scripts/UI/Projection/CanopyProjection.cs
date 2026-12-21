using System;
using Cameras;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace UI.Projection
{
    [RequireComponent(typeof(Camera), typeof(UniversalAdditionalCameraData))]
    public sealed class CanopyProjection : MonoBehaviour, ICanopySource
    {
        private const float TearSeconds = .35f;

        [SerializeField] private CanopyProjectionFeature feature;
        [SerializeField] private CanopyProjectionProfile profile;

        private Camera inkCamera;
        private Camera sceneCamera;
        private RTHandle ink;
        private RTHandle inkColor;
        private CanopyProjectionPass pass;
        private Func<CanopyFrame> observe;
        private CanopyStateBlend blend;
        private float tornAt = float.NegativeInfinity;
        private float tearStrength;

        public Camera Camera => inkCamera;
        public CanopyProjectionProfile Profile => profile;
        public bool EffectsEnabled => profile.personalityEnabled && CanopyEffectsSetting.Enabled;
        public CanopySettings Settings => blend.Settings;
        public CanopyFrame Frame { get; private set; } = CanopyFrame.Idle;
        RenderTexture ICanopySource.Ink => ink.rt;
        RTHandle ICanopySource.InkColor => inkColor;
        CanopyScreen ICanopySource.Screen => CanopyScreen.Own(new Vector2(ink.rt.width, ink.rt.height));

        private void Awake()
        {
            inkCamera = GetComponent<Camera>();
            var cameraData = GetComponent<UniversalAdditionalCameraData>();
            if (!feature || !feature.ProjectionShader || !profile)
                throw new InvalidOperationException($"CanopyProjection on '{name}' needs its feature, shader and profile.");
            cameraData.renderType = CameraRenderType.Base;
            cameraData.renderPostProcessing = false;
            inkCamera.clearFlags = CameraClearFlags.SolidColor;
            inkCamera.backgroundColor = Color.clear;
            inkCamera.allowHDR = false;
            inkCamera.allowMSAA = false;
        }

        public void Initialize(Camera camera, Func<CanopyFrame> observe = null)
        {
            if (!camera) throw new ArgumentNullException(nameof(camera));
            if (sceneCamera) throw new InvalidOperationException("CanopyProjection is already initialized.");
            sceneCamera = camera;
            this.observe = observe;
            blend = new CanopyStateBlend(profile);
            Bind();
            SynchronizeCamera();
        }

        /// <summary>Tears the canopy for a moment when the frame it observes carries no glitch of its own.</summary>
        public void Tear(float strength)
        {
            tornAt = Time.unscaledTime;
            tearStrength = strength;
        }

        private void Bind()
        {
            pass = CanopyProjectionPass.ToScreen(this, feature.ProjectionShader, profile);
            feature.Bind(sceneCamera, pass);
            inkCamera.enabled = true;
        }

        private void OnEnable()
        {
            if (sceneCamera) Bind();
        }

        private void LateUpdate()
        {
            if (!sceneCamera) return;
            var frame = observe?.Invoke() ?? CanopyFrame.Idle;
            var tearAge = Time.unscaledTime - tornAt;
            if (frame.GlitchAge < 0f && tearAge < TearSeconds)
                frame = frame.WithGlitch(tearAge, tearStrength * CameraSettings.ShakeScale);
            Frame = frame;
            blend.Tick(frame.State, Time.unscaledDeltaTime);
            SynchronizeCamera();
        }

        private void SynchronizeCamera()
        {
            inkCamera.transform.SetPositionAndRotation(sceneCamera.transform.position, sceneCamera.transform.rotation);
            inkCamera.orthographic = sceneCamera.orthographic;
            inkCamera.orthographicSize = sceneCamera.orthographicSize;
            inkCamera.fieldOfView = sceneCamera.fieldOfView;
            inkCamera.nearClipPlane = sceneCamera.nearClipPlane;
            inkCamera.farClipPlane = sceneCamera.farClipPlane;
            inkCamera.aspect = sceneCamera.aspect;
            inkCamera.depth = sceneCamera.depth - 1f;
            var width = sceneCamera.pixelWidth;
            var height = sceneCamera.pixelHeight;
            if (ink != null && ink.rt.width == width && ink.rt.height == height) return;
            inkCamera.targetTexture = null;
            inkColor?.Release();
            ink?.Release();
            var descriptor = new RenderTextureDescriptor(width, height)
            {
                graphicsFormat = GraphicsFormat.R8G8B8A8_SRGB,
                depthStencilFormat = GraphicsFormat.D24_UNorm_S8_UInt,
                msaaSamples = 1
            };
            var target = new RenderTexture(descriptor)
            {
                name = "HudInk", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp
            };
            target.Create();
            ink = RTHandles.Alloc(target, transferOwnership: true);
            // RenderGraph imports color and depth as separate resources.
            inkColor = RTHandles.Alloc(new RenderTargetIdentifier(target), "HudInk color");
            pass.ResetHistory();
            inkCamera.targetTexture = ink.rt;
        }

        private void OnDisable()
        {
            if (pass == null) return;
            feature.Unbind(sceneCamera, pass);
            inkCamera.enabled = false;
            inkCamera.targetTexture = null;
            inkColor?.Release();
            inkColor = null;
            ink?.Release();
            ink = null;
            pass.Dispose();
            pass = null;
        }
    }
}
