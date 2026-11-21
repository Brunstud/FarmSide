Shader "FarmSide/Zijian/Buried Paper"
{
    Properties { _InkMask ("Message ink", 2D) = "black" {} }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_InkMask);
            SAMPLER(sampler_InkMask);

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 paperUV : TEXCOORD0;
                float3 toEyeWS : TEXCOORD1;
                float3 faceWS : TEXCOORD2;
                float front : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.paperUV = input.positionOS.xz + 0.5;
                output.front = step(0.9, input.normalOS.y);
                output.faceWS = TransformObjectToWorldNormal(float3(0, 1, 0));
                output.toEyeWS = GetCameraPositionWS() - TransformObjectToWorld(float3(0, 0, 0));
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.paperUV;
                float2 margin = min(uv, 1.0 - uv);
                float edge = smoothstep(0, 0.065, min(margin.x, margin.y));
                float fold = 1.0 - smoothstep(0, 0.013, abs(uv.x - 0.49 - 0.02 * uv.y));
                half3 paper = lerp(half3(.52,.37,.20), half3(.86,.76,.56), edge) * (1.0 - .12 * fold);
                float facing = dot(normalize(input.toEyeWS), normalize(input.faceWS));
                // Reveal the ink between roughly 34 and 59 degrees off the front normal.
                float reveal = smoothstep(.51,.59,facing) * (1.0 - smoothstep(.76,.83,facing));
                float ink = SAMPLE_TEXTURE2D(_InkMask, sampler_InkMask, uv).r;
                return half4(lerp(paper, half3(.028,.018,.012), ink * reveal * input.front), 1);
            }
            ENDHLSL
        }
    }
}
