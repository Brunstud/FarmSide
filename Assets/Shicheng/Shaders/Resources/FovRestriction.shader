// I-B: head-locked comfort mask (FOV restriction). A small quad parented to the camera; alpha is a radial ramp computed
// from the VIEW-SPACE direction of each fragment (tan of the angle from the eye's own forward axis), so it is identical
// in both eyes (Single Pass Instanced) and independent of where the quad sits. No textures, no lighting.
// Lives in a Resources folder so Shader.Find still works in a player build (nothing else references it).
Shader "FarmSide/FovRestriction"
{
    Properties
    {
        _Color ("Mask Color", Color) = (0,0,0,1)
        _Inner ("Inner tan (alpha 0)", Float) = 3
        _Outer ("Outer tan (alpha 1)", Float) = 4
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Overlay" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZTest Always
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Inner;
                float _Outer;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionVS : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float3 positionWS = TransformObjectToWorld(input.positionOS);
                output.positionCS = TransformWorldToHClip(positionWS);
                output.positionVS = TransformWorldToView(positionWS);   // per eye: the eye's own view matrix
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                // View space looks down -Z: tan(angle from the optical axis) = |xy| / -z.
                float t = length(input.positionVS.xy) / max(-input.positionVS.z, 0.0001);
                float a = smoothstep(_Inner, _Outer, t);
                return half4(_Color.rgb, _Color.a * a);
            }
            ENDHLSL
        }
    }
}
