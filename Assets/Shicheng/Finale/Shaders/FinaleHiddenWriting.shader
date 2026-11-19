Shader "FarmSide/Finale/Hidden Writing"
{
    Properties
    {
        _MainTex ("TMP font atlas", 2D) = "white" {}
        [HideInInspector] _GradientScale ("TMP gradient scale", Float) = 5
        [HideInInspector] _TextureWidth ("TMP atlas width", Float) = 1024
        [HideInInspector] _TextureHeight ("TMP atlas height", Float) = 1024
        [HideInInspector] _WeightNormal ("TMP normal weight", Float) = 0
        [HideInInspector] _WeightBold ("TMP bold weight", Float) = 0
        [Enum(Blacklight,0,Floor,1)] _ClueMode ("Mode", Float) = 0
        [HDR] _InkColor ("UV ink", Color) = (1, 1, 1, 1)
        _GrooveColor ("Floor groove", Color) = (0, 0, 0, 1)
        _LipColor ("Floor lip", Color) = (0, 0, 0, 1)
        _FloorDirectionOS ("Direction toward reader", Vector) = (0, 0, -1, 0)
        _FloorAngle ("Cosines of outer and inner angles", Vector) = (0, 1, 0, 0)
        _FloorOpacity ("Groove opacity", Range(0, 1)) = 0
        _LipTexels ("Lip offset in atlas texels", Float) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" "DisableBatching" = "True" }
        Pass
        {
            Name "HiddenWriting"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Back
            ZTest LEqual
            ZWrite Off
            Blend One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_TexelSize;
                float4 _InkColor;
                float4 _GrooveColor;
                float4 _LipColor;
                float4 _FloorDirectionOS;
                float4 _FloorAngle;
                float _ClueMode;
                float _FloorOpacity;
                float _LipTexels;
            CBUFFER_END

            float3 _FinaleUVPosition;
            float3 _FinaleUVDirection;
            // Inner cosine, outer cosine, range, start of the distance fade as a fraction of range.
            float4 _FinaleUVCone;
            float _FinaleUVEnabled;

            struct Attributes
            {
                float3 positionOS : POSITION;
                float4 atlasUV : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 atlasUV : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 floorDirectionWS : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.positionWS = TransformObjectToWorld(input.positionOS);
                output.floorDirectionWS = TransformObjectToWorldDir(_FloorDirectionOS.xyz);
                output.atlasUV = input.atlasUV.xy;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float distanceField = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.atlasUV).a;
                float edge = max(fwidth(distanceField) * 0.5, 0.001);
                float glyph = smoothstep(0.5 - edge, 0.5 + edge, distanceField);

                if (_ClueMode < 0.5)
                {
                    if (_FinaleUVEnabled < 0.5) return 0;
                    float3 fromLamp = input.positionWS - _FinaleUVPosition;
                    float range = length(fromLamp);
                    float cosine = dot(_FinaleUVDirection, fromLamp) / max(range, 0.0001);
                    float angleFade = smoothstep(_FinaleUVCone.y, _FinaleUVCone.x, cosine);
                    float rangeFade = 1.0 - smoothstep(_FinaleUVCone.z * _FinaleUVCone.w, _FinaleUVCone.z, range);
                    half alpha = glyph * angleFade * rangeFade * _InkColor.a;
                    return half4(_InkColor.rgb * alpha, alpha);
                }

                // Project each eye separately, but drive the angle fade from the same head centre.
                #if defined(USING_STEREO_MATRICES)
                    float3 head = (unity_StereoWorldSpaceCameraPos[0] + unity_StereoWorldSpaceCameraPos[1]) * 0.5;
                #else
                    float3 head = GetCameraPositionWS();
                #endif
                float3 toReader = head - input.positionWS;
                float alignment = dot(toReader / max(length(toReader), 0.0001), input.floorDirectionWS);
                float viewFade = smoothstep(_FloorAngle.x, _FloorAngle.y, alignment) * _FloorOpacity;
                float insetField = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex,
                    input.atlasUV + float2(0, _MainTex_TexelSize.y * _LipTexels)).a;
                float inset = smoothstep(0.5 - edge, 0.5 + edge, insetField);
                float lip = saturate(glyph - inset);
                half3 pigment = lerp(_GrooveColor.rgb, _LipColor.rgb, lip);
                half alpha = glyph * viewFade;
                return half4(pigment * alpha, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
