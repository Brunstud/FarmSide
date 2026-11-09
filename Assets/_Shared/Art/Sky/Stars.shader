// Soft additive star dots for particle billboards.
// No fog so stars stay visible through distance fog. Supports single-pass instanced XR.
// Vertex color RGB = tint, vertex color A = per-star twinkle phase (not transparency).
Shader "FarmSide/Stars"
{
    Properties
    {
        _Fade ("Night Fade", Range(0, 1)) = 1
        _Twinkle ("Twinkle Amount", Range(0, 1)) = 0.3
        _TwinkleSpeed ("Twinkle Speed", Float) = 1.5
    }
    SubShader
    {
        // Render after the skybox but before the moon (Transparent).
        Tags { "Queue"="Transparent-100" "RenderType"="Transparent" "IgnoreProjector"="True" "PreviewType"="Plane" }
        Pass
        {
            Blend SrcAlpha One      // additive: stars only add light
            ZWrite Off
            Cull Off

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            float _Fade;
            float _Twinkle;
            float _TwinkleSpeed;

            struct appdata
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.uv = v.uv;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                // Soft round dot: bright core, smooth falloff to the quad edge.
                float r = length(i.uv - 0.5) * 2.0;
                float core = saturate(1.0 - r);   // not named "dot": that would shadow the HLSL intrinsic
                core *= core;

                // Per-star twinkle using the phase stored in vertex alpha.
                float phase = i.color.a * 6.2831853;
                float speed = _TwinkleSpeed * (0.6 + i.color.a);
                float tw = 1.0 - _Twinkle * (0.5 + 0.5 * sin(_Time.y * speed + phase));

                return fixed4(i.color.rgb, core * tw * _Fade);
            }
            ENDCG
        }
    }
}
