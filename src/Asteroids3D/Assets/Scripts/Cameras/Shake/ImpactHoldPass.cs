using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace Cameras.Shake
{
    internal sealed class ImpactHoldPass : ScriptableRenderPass
    {
        private const double Duration = 0.05;
        private readonly Camera camera;
        private readonly UniversalAdditionalCameraData cameraData;
        private readonly List<Vector3> contacts = new();
        private RTHandle snapshot;
        private double releaseAt;
        private int contactFrame;

        internal ImpactHoldPass(Camera camera, UniversalAdditionalCameraData cameraData)
        {
            this.camera = camera;
            this.cameraData = cameraData;
            // Enqueue before the renderer features so the canopy draws over the held world.
            renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing;
            requiresIntermediateTexture = true;
        }

        internal void Request(Vector3 point)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            if (snapshot != null)
            {
                if (Time.unscaledTimeAsDouble < releaseAt) return;
                Clear();
            }
            if (contacts.Count == 0) RenderPipelineManager.beginCameraRendering += Enqueue;
            else if (contactFrame != Time.frameCount) contacts.Clear();
            contactFrame = Time.frameCount;
            contacts.Add(point);
        }

        private void Enqueue(ScriptableRenderContext context, Camera renderingCamera)
        {
            if (renderingCamera != camera) return;
            if (snapshot == null ? !HasVisibleContact() : Time.unscaledTimeAsDouble >= releaseAt)
            {
                Clear();
                return;
            }

            cameraData.scriptableRenderer.EnqueuePass(this);
        }

        private bool HasVisibleContact()
        {
            if (contactFrame != Time.frameCount) return false;
            foreach (var point in contacts)
            {
                var viewport = camera.WorldToViewportPoint(point);
                if (viewport.z >= camera.nearClipPlane && viewport.z <= camera.farClipPlane &&
                    viewport.x >= 0f && viewport.x <= 1f && viewport.y >= 0f && viewport.y <= 1f)
                    return true;
            }
            return false;
        }

        public override void RecordRenderGraph(RenderGraph graph, ContextContainer frameData)
        {
            var world = frameData.Get<UniversalResourceData>().activeColorTexture;
            if (snapshot != null)
            {
                graph.AddBlitPass(graph.ImportTexture(snapshot), world, Vector2.one, Vector2.zero,
                    passName: "Hold impact frame");
                return;
            }

            var descriptor = frameData.Get<UniversalCameraData>().cameraTargetDescriptor;
            var source = graph.GetTextureDesc(world);
            descriptor.width = source.width;
            descriptor.height = source.height;
            descriptor.graphicsFormat = source.colorFormat;
            descriptor.depthStencilFormat = GraphicsFormat.None;
            descriptor.msaaSamples = 1;
            descriptor.bindMS = false;
            snapshot = RTHandles.Alloc(descriptor, name: "Impact frame");
            graph.AddBlitPass(world, graph.ImportTexture(snapshot), Vector2.one, Vector2.zero,
                passName: "Capture impact frame");
            releaseAt = Time.unscaledTimeAsDouble + Duration;
            contacts.Clear();
        }

        internal void Clear()
        {
            RenderPipelineManager.beginCameraRendering -= Enqueue;
            contacts.Clear();
            snapshot?.Release();
            snapshot = null;
        }
    }
}
