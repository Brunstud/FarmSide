// Soft glowing moon disc drawn on a camera-facing quad.
// No fog, so the moon stays visible through distance fog. Supports single-pass instanced XR.
Shader "FarmSide/MoonDisc"
{
    Properties
    {
        _Color ("Color", Color) = (0.85, 0.9, 1, 1)
        _Softness ("Edge Softness", Range(0.001, 0.2)) = 0.03
        _Glow ("Glow Strength", Range(0, 1)) = 0.35
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            fixed4 _Color;
            float _Softness;
            float _Glow;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                // r = 0 at the center, 1 at the quad edge. Disc radius is 0.5; the rest is glow.
                float r = length(i.uv - 0.5) * 2.0;
                float disc = 1.0 - smoothstep(0.5 - _Softness, 0.5, r);
                float glow = saturate(1.0 - r) * _Glow;
                // Slight limb darkening so the disc reads as a sphere.
                float shade = lerp(0.8, 1.0, saturate(1.0 - r * 1.6));
                float a = saturate(disc + glow * (1.0 - disc)) * _Color.a;
                return fixed4(_Color.rgb * lerp(1.0, shade, disc), a);
            }
            ENDCG
        }
    }
}
