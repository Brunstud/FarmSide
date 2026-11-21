// Instanced meadow grass and wildflowers for the M7 menu (URP, Single Pass Instanced stereo).
// Vertex colour: alpha 1 = use the base-to-tip grass gradient tinted by RGB; alpha 0 = use RGB directly (petals).
// UV.y is the height along the blade and doubles as the wind weight.
Shader "FarmSide/MenuGrass"
{
    Properties
    {
        _BaseColor ("Base", Color) = (0.20, 0.36, 0.14, 1)
        _TipColor ("Tip", Color) = (0.64, 0.78, 0.36, 1)
        _Wind ("Wind (dir x, dir z, strength, speed)", Vector) = (0.8, 0.6, 0.12, 1.3)
        _Translucency ("Back Light", Range(0, 1)) = 0.35
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _TipColor;
            float4 _Wind;
            half _Translucency;
        CBUFFER_END

        float Hash(float2 p)
        {
            return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
        }

        // Bends the blade along the wind; the root (uv.y = 0) never moves.
        float3 WindOffset(float3 rootWS, float weight)
        {
            float2 dir = normalize(_Wind.xy + 1e-5);
            float phase = dot(rootWS.xz, float2(0.37, 0.53)) + Hash(rootWS.xz) * 6.2831;
            float t = _Time.y * _Wind.w;
            float sway = sin(t + phase) * 0.6 + sin(t * 2.3 + phase * 1.7) * 0.25 + 0.35;
            float gust = sin(t * 0.37 + dot(rootWS.xz, dir) * 0.15) * 0.5 + 0.5;
            float amount = sway * (0.6 + gust * 0.6) * _Wind.z * weight * weight;
            return float3(dir.x * amount, -abs(amount) * 0.3, dir.y * amount);
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half3 albedo : COLOR;
                float3 normalWS : TEXCOORD0;
                half fog : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                float3 rootWS = TransformObjectToWorld(float3(0, 0, 0));
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz) + WindOffset(rootWS, input.uv.y);
                output.positionCS = TransformWorldToHClip(positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);

                half variation = lerp(0.85, 1.1, Hash(rootWS.xz + 3.1));
                half3 gradient = lerp(_BaseColor.rgb, _TipColor.rgb, input.uv.y) * input.color.rgb * variation;
                output.albedo = lerp(input.color.rgb, gradient, input.color.a);
                output.fog = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float3 normal = normalize(input.normalWS) * IS_FRONT_VFACE(face, 1.0, -1.0);
                Light light = GetMainLight();
                half facing = dot(normal, light.direction);
                half diffuse = saturate(facing) * 0.75 + 0.25;
                half back = saturate(-facing) * _Translucency;
                half3 colour = input.albedo * (light.color * (diffuse + back) + SampleSH(normal));
                colour = MixFog(colour, input.fog);
                return half4(colour, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            Cull Off
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float3 rootWS = TransformObjectToWorld(float3(0, 0, 0));
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz) + WindOffset(rootWS, input.uv.y);
                output.positionCS = TransformWorldToHClip(positionWS);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                return 0;
            }
            ENDHLSL
        }
    }
    FallBack Off
}
