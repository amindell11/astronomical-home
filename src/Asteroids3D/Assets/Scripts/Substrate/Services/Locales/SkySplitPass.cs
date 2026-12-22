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

        private static readonly int BlitTexture = Shader.PropertyToID("_BlitTexture");
        private static readonly int BlitScaleBias = Shader.PropertyToID("_BlitScaleBias");
        private static readonly int BlurStep = Shader.PropertyToID("_SceneryBlurStep");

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

            if (SceneryBlur.Separate)
                DrawSeparateScenery(graph, frameData, descriptor, resources);
            else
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
            return AllocateColor(graph, Mathf.Max(1, descriptor.width / 2), Mathf.Max(1, descriptor.height / 2),
                MSAASamples.None, name);
        }

        private static TextureHandle AllocateColor(RenderGraph graph, int width, int height, MSAASamples samples, string name)
        {
            return graph.CreateTexture(new TextureDesc(width, height)
            {
                name = name,
                colorFormat = GraphicsFormat.R16G16B16A16_SFloat,
                msaaSamples = samples,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                clearBuffer = true,
                clearColor = Color.clear
            });
        }

        private void DrawSeparateScenery(RenderGraph graph, ContextContainer frameData,
            RenderTextureDescriptor descriptor, UniversalResourceData resources)
        {
            var width = descriptor.width;
            var height = descriptor.height;
            var samples = (MSAASamples)descriptor.msaaSamples;
            var scenery = AllocateColor(graph, width, height, samples, "Fly-over scenery color");
            var depthFormat = SystemInfo.IsFormatSupported(GraphicsFormat.D32_SFloat_S8_UInt, GraphicsFormatUsage.Render)
                ? GraphicsFormat.D32_SFloat_S8_UInt : GraphicsFormat.D24_UNorm_S8_UInt;
            var depth = graph.CreateTexture(new TextureDesc(width, height)
            {
                name = "Fly-over scenery depth",
                format = depthFormat,
                msaaSamples = samples,
                clearBuffer = true
            });

            var flyOver = 1 << LayerIds.FlyOver;
            Draw(graph, frameData, scenery, depth, 0, 2500, "Fly-over opaque", AccessFlags.ReadWrite,
                flyOver, SortingCriteria.CommonOpaque);
            Draw(graph, frameData, scenery, depth, 2985, 2985, "Fly-over scenery sprites", AccessFlags.ReadWrite);
            Draw(graph, frameData, scenery, depth, 2501, 5000, "Fly-over transparent", AccessFlags.ReadWrite, flyOver);

            if (SceneryBlur.Pixels > 0f)
            {
                var sigma = SceneryBlur.Pixels * height / 1080f;
                var horizontal = AllocateColor(graph, width, height, MSAASamples.None, "Scenery blur horizontal");
                var vertical = AllocateColor(graph, width, height, MSAASamples.None, "Scenery blur vertical");
                Blur(graph, scenery, horizontal, new Vector4(sigma / width, 0f, 0f, 0f), "Scenery blur horizontal");
                Blur(graph, horizontal, vertical, new Vector4(0f, sigma / height, 0f, 0f), "Scenery blur vertical");
                scenery = vertical;
            }

            Composite(graph, scenery, resources.activeColorTexture, resources.activeDepthTexture, 0, "Fly-over composite");
        }

        private void Blur(RenderGraph graph, TextureHandle source, TextureHandle destination, Vector4 step, string name)
        {
            using var builder = graph.AddRasterRenderPass<BlurData>(name, out var data);
            data.source = source;
            data.material = composite;
            data.properties = new MaterialPropertyBlock();
            data.properties.SetVector(BlitScaleBias, new Vector4(1f, 1f, 0f, 0f));
            data.properties.SetVector(BlurStep, step);
            builder.UseTexture(source, AccessFlags.Read);
            builder.SetRenderAttachment(destination, 0, AccessFlags.WriteAll);
            builder.SetRenderFunc((BlurData pass, RasterGraphContext context) =>
            {
                pass.properties.SetTexture(BlitTexture, (Texture)pass.source);
                context.cmd.DrawProcedural(Matrix4x4.identity, pass.material, 2, MeshTopology.Triangles, 3, 1, pass.properties);
            });
        }

        private static void Draw(RenderGraph graph, ContextContainer frameData, TextureHandle color, TextureHandle depth,
            int firstQueue, int lastQueue, string name, AccessFlags depthAccess = AccessFlags.Read,
            int? layerMask = null, SortingCriteria sort = SortingCriteria.CommonTransparent)
        {
            var rendering = frameData.Get<UniversalRenderingData>();
            var drawing = RenderingUtils.CreateDrawingSettings(ShaderTags, rendering,
                frameData.Get<UniversalCameraData>(), frameData.Get<UniversalLightData>(), sort);
            var filtering = new FilteringSettings(new RenderQueueRange(firstQueue, lastQueue), layerMask ?? (1 << LayerIds.Sky));
            using var builder = graph.AddRasterRenderPass<DrawData>(name, out var data);
            data.list = graph.CreateRendererList(new RendererListParams(rendering.cullResults, drawing, filtering));
            builder.UseRendererList(data.list);
            builder.SetRenderAttachment(color, 0, AccessFlags.ReadWrite);
            if (depth.IsValid()) builder.SetRenderAttachmentDepth(depth, depthAccess);
            if (layerMask.HasValue)
            {
                var resources = frameData.Get<UniversalResourceData>();
                if (resources.mainShadowsTexture.IsValid()) builder.UseTexture(resources.mainShadowsTexture, AccessFlags.Read);
                if (resources.additionalShadowsTexture.IsValid()) builder.UseTexture(resources.additionalShadowsTexture, AccessFlags.Read);
                builder.UseAllGlobalTextures(true);
            }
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

        private sealed class BlurData
        {
            public TextureHandle source;
            public Material material;
            public MaterialPropertyBlock properties;
        }

        private sealed class CompositeData
        {
            public TextureHandle source;
            public Material material;
            public int shaderPass;
        }
    }
}
