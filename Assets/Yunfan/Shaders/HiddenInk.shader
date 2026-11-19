// Text that hides itself. Works as a TextMeshPro material (samples the font's SDF atlas).
// Viewer mode: only visible when looked at from one direction.
// Blacklight mode: only visible where the blacklight prop is pointing, and only while it
// points at the page from the readable direction (e.g. straight down onto it).
Shader "Yunfan/HiddenInk"
{
    Properties
    {
        _MainTex ("Font Atlas", 2D) = "white" {}
        _InkColor ("Ink Colour", Color) = (1, 1, 1, 1)
        [Toggle] _Blacklight ("Blacklight Mode", Float) = 0
        _ViewDir ("Readable Direction (world, text to eye or to lamp)", Vector) = (0, 0, 1, 0)
        _InnerAngle ("Fully Visible Within (deg)", Float) = 10
        _OuterAngle ("Invisible Beyond (deg)", Float) = 20
        _Range ("Blacklight Range (m)", Float) = 1.5
        _FaceAngle ("Blacklight Must Come From Within (deg)", Float) = 30
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _InkColor;
                float4 _ViewDir;
                float _Blacklight;
                float _InnerAngle;
                float _OuterAngle;
                float _Range;
                float _FaceAngle;
            CBUFFER_END

            // set every frame by the blacklight prop; w of the position is 1 while it is switched on
            float4 _InkLampPos;
            float4 _InkLampDir;

            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.color = v.color * _InkColor;
                o.uv = v.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                // glyph shape from the distance field
                half sdf = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).a;
                half edge = max(fwidth(sdf), 0.001);
                half glyph = smoothstep(0.5 - edge, 0.5 + edge, sdf);

                float cosAngle;
                float fade = 1.0;
                if (_Blacklight > 0.5)
                {
                    // angle between where the lamp points and the way from the lamp to this pixel
                    float3 toPixel = i.positionWS - _InkLampPos.xyz;
                    float dist = max(length(toPixel), 0.0001);
                    cosAngle = dot(toPixel / dist, normalize(_InkLampDir.xyz));
                    fade = _InkLampPos.w * step(dist, _Range);
                    // and the lamp has to shine against the readable direction, not from the side
                    fade *= step(cos(radians(_FaceAngle)), dot(-normalize(_InkLampDir.xyz), normalize(_ViewDir.xyz)));
                }
                else
                {
                    // angle between the readable direction and the way from this pixel to the eye
                    float3 toEye = normalize(GetCameraPositionWS() - i.positionWS);
                    cosAngle = dot(toEye, normalize(_ViewDir.xyz));
                }
                half visible = smoothstep(cos(radians(_OuterAngle)), cos(radians(_InnerAngle)), cosAngle) * fade;

                return half4(i.color.rgb, i.color.a * glyph * visible);
            }
            ENDHLSL
        }
    }
}
