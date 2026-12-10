using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Substrate.Services.Locales
{
    public sealed class SkySplitFeature : ScriptableRendererFeature
    {
        [SerializeField, Tooltip("HDR sky compositor shader: depth-tests the far sky and blends the close nebula at native resolution.")]
        private Shader compositeShader;

        private Material composite;
        private SkySplitPass pass;

        public override void Create()
        {
            CoreUtils.Destroy(composite);
            composite = null;
            pass = null;
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            var cameraData = renderingData.cameraData;
            // URP's editor preview pass ignores the renderer's transparent layer mask.
            if (cameraData.isPreviewCamera || (cameraData.camera.cullingMask & (1 << LayerIds.Sky)) == 0) return;
            if (pass == null)
            {
                if (!compositeShader) throw new InvalidOperationException("SkySplitFeature requires its composite shader.");
                composite = CoreUtils.CreateEngineMaterial(compositeShader);
                pass = new SkySplitPass(composite);
            }

            renderer.EnqueuePass(pass);
        }

        protected override void Dispose(bool disposing)
        {
            CoreUtils.Destroy(composite);
            composite = null;
            pass = null;
        }
    }
}
