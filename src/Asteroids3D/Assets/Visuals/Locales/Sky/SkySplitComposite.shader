Shader "Hidden/Locales/Sky Split Composite"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Cull Off
        ZWrite Off
        Blend One OneMinusSrcAlpha

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

        Varyings VertFar(Attributes input)
        {
            Varyings output = Vert(input);
            output.positionCS.z = UNITY_RAW_FAR_CLIP_VALUE;
            return output;
        }

        Varyings VertClose(Attributes input)
        {
            Varyings output = Vert(input);
            // Place close nebula between thickest Z = 0 hulls (+-3.55) and FlyOverFloor (6).
            float4 planeClip = TransformWorldToHClip(float3(_WorldSpaceCameraPos.x, _WorldSpaceCameraPos.y, 4.5));
            output.positionCS.z = planeClip.z / planeClip.w * output.positionCS.w;
            return output;
        }

        half4 Frag(Varyings input) : SV_Target
        {
            return SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, input.texcoord);
        }
        ENDHLSL

        Pass
        {
            Name "Far sky"
            ZTest LEqual
            HLSLPROGRAM
            #pragma vertex VertFar
            #pragma fragment Frag
            ENDHLSL
        }

        Pass
        {
            Name "Close nebula"
            ZTest LEqual
            HLSLPROGRAM
            #pragma vertex VertClose
            #pragma fragment Frag
            ENDHLSL
        }
    }
}
