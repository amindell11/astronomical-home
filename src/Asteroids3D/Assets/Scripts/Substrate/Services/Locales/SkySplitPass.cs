using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace Substrate.Services.Locales
{
    internal sealed class SkySplitPass : ScriptableRenderPass
    {
        private static readonly List<ShaderTagId> ShaderTags = new()
        {
            new("SRPDefaultUnlit"), new("UniversalForward"), new("UniversalForwardOnly")
        };

        private readonly Material composite;

        internal SkySplitPass(Material composite)
        {
            this.composite = composite;
            renderPassEvent = RenderPassEvent.BeforeRenderingTransparents;
            requiresIntermediateTexture = true;
        }

        public override void RecordRenderGraph(RenderGraph graph, ContextContainer frameData)
        {
            var resources = frameData.Get<UniversalResourceData>();
            var descriptor = frameData.Get<UniversalCameraData>().cameraTargetDescriptor;
            var far = Allocate(graph, descriptor, "Half-resolution far sky");
            var close = Allocate(graph, descriptor, "Half-resolution close nebula");

            Draw(graph, frameData, far, TextureHandle.nullHandle, 2900, 2980, "Sky split far draw");
            Composite(graph, far, resources.activeColorTexture, resources.activeDepthTexture, 0, "Sky split far composite");

            // Distant scenery shares the Sky layer but needs native depth and resolution.
            Draw(graph, frameData, resources.activeColorTexture, resources.activeDepthTexture, 2985, 2985, "Sky split scenery");

            Draw(graph, frameData, close, TextureHandle.nullHandle, 2990, 2990, "Sky split close draw");
            Composite(graph, close, resources.activeColorTexture, resources.activeDepthTexture, 1, "Sky split close composite");
        }

#pragma warning disable CS0618
        public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
        {
            // Native gizmo captures enable compatibility mode, which bypasses RecordRenderGraph.
            var drawing = CreateDrawingSettings(ShaderTags, ref renderingData, SortingCriteria.CommonTransparent);
            var filtering = new FilteringSettings(RenderQueueRange.transparent, 1 << LayerIds.Sky);
            var listParams = new RendererListParams(renderingData.cullResults, drawing, filtering);
            var list = context.CreateRendererList(ref listParams);
            var cmd = CommandBufferPool.Get("Sky split compatibility");
            try
            {
                cmd.DrawRendererList(list);
                context.ExecuteCommandBuffer(cmd);
            }
            finally
            {
                CommandBufferPool.Release(cmd);
            }
        }
#pragma warning restore CS0618

        private static TextureHandle Allocate(RenderGraph graph, RenderTextureDescriptor descriptor, string name)
        {
            return graph.CreateTexture(new TextureDesc(Mathf.Max(1, descriptor.width / 2), Mathf.Max(1, descriptor.height / 2))
            {
                name = name,
                colorFormat = GraphicsFormat.R16G16B16A16_SFloat,
                msaaSamples = MSAASamples.None,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                clearBuffer = true,
                clearColor = Color.clear
            });
        }

        private static void Draw(RenderGraph graph, ContextContainer frameData, TextureHandle color, TextureHandle depth,
            int firstQueue, int lastQueue, string name)
        {
            var rendering = frameData.Get<UniversalRenderingData>();
            var drawing = RenderingUtils.CreateDrawingSettings(ShaderTags, rendering,
                frameData.Get<UniversalCameraData>(), frameData.Get<UniversalLightData>(), SortingCriteria.CommonTransparent);
            var filtering = new FilteringSettings(new RenderQueueRange(firstQueue, lastQueue), 1 << LayerIds.Sky);
            using var builder = graph.AddRasterRenderPass<DrawData>(name, out var data);
            data.list = graph.CreateRendererList(new RendererListParams(rendering.cullResults, drawing, filtering));
            builder.UseRendererList(data.list);
            builder.SetRenderAttachment(color, 0, AccessFlags.ReadWrite);
            if (depth.IsValid()) builder.SetRenderAttachmentDepth(depth, AccessFlags.Read);
            builder.SetRenderFunc((DrawData pass, RasterGraphContext context) => context.cmd.DrawRendererList(pass.list));
        }

        private void Composite(RenderGraph graph, TextureHandle source, TextureHandle color, TextureHandle depth,
            int shaderPass, string name)
        {
            using var builder = graph.AddRasterRenderPass<CompositeData>(name, out var data);
            data.source = source;
            data.material = composite;
            data.shaderPass = shaderPass;
            builder.UseTexture(source, AccessFlags.Read);
            builder.SetRenderAttachment(color, 0, AccessFlags.ReadWrite);
            builder.SetRenderAttachmentDepth(depth, AccessFlags.Read);
            builder.SetRenderFunc((CompositeData pass, RasterGraphContext context) =>
                Blitter.BlitTexture(context.cmd, pass.source, new Vector4(1f, 1f, 0f, 0f), pass.material, pass.shaderPass));
        }

        private sealed class DrawData
        {
            public RendererListHandle list;
        }

        private sealed class CompositeData
        {
            public TextureHandle source;
            public Material material;
            public int shaderPass;
        }
    }
}
