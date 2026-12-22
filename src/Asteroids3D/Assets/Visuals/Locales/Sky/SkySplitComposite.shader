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
            // Sit past Z = 0 hulls (+-3.55) and ahead of FlyOverFloor (6).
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

        Pass
        {
            Name "Scenery blur"
            ZTest Always
            Blend Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment FragBlur

            float2 _SceneryBlurStep;

            float4 FragBlur(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float4 sum = 0.0;
                float totalWeight = 0.0;
                [unroll]
                for (int tap = -8; tap <= 8; tap++)
                {
                    float offset = tap * (3.0 / 8.0);
                    float weight = exp(-0.5 * offset * offset);
                    float2 uv = input.texcoord + offset * _SceneryBlurStep;
                    sum += SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv) * weight;
                    totalWeight += weight;
                }
                return sum / totalWeight;
            }
            ENDHLSL
        }
    }
}
