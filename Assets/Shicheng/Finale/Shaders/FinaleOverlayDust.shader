// FarmSide/Finale/Overlay Dust - Ending B credits petals / light dust (session E). Unlit, alpha blended, procedural soft
// disc from the particle quad's UV (no texture), tinted by the vertex colour (particle colour over lifetime) and _BaseColor
// (the rig fades its alpha). ZTest Always + a render queue above the black ScreenFader quad (the rig sets 4994 while the
// fader is moved to 4990), so the dust is drawn over the black cover without ever revealing the cellar behind it.
// Single-pass instanced / multiview ready (Quest).
Shader "FarmSide/Finale/Overlay Dust"
{
    Properties
    {
        _BaseColor ("Color", Color) = (1, 0.72, 0.85, 1)
        _Softness ("Edge Softness", Range(0.05, 1)) = 0.65
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Overlay" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" }

        Pass
        {
            Name "OverlayDust"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _Softness;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.color = input.color * _BaseColor;
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                // radial falloff: 1 in the centre, 0 at the quad's inscribed circle
                half r = length(input.uv * 2.0 - 1.0);
                half disc = 1.0h - smoothstep(1.0h - _Softness, 1.0h, r);
                return half4(input.color.rgb, input.color.a * disc);
            }
            ENDHLSL
        }
    }
}
