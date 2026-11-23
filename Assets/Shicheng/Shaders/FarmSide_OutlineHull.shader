// I-C: inverted-hull VERTEX outline for key story items (URP, Quest friendly: one pass, no geometry shader, no post effect).
// The vertex shader pushes every vertex out along its (smoothed) normal in WORLD space and the pass draws only the back faces
// (Cull Front) in one flat colour, so only the rim that sticks out behind the lit object stays visible.
//   _OutlineWidth   world units (0.004 = 4 mm) at the reference distance
//   _DistanceScale  0 = constant world width (thinner on screen when far); 1 = constant on-screen width
//                   (width grows with the distance to the eye, reference distance _ReferenceDistance)
//   _SmoothBlend    hard-edged meshes have split normals, so a plain normal push opens cracks at the edges. This blends the
//                   normal with the direction from _OutlineCenter (object space; StoryItemOutline sets it to the mesh bounds
//                   centre) to the vertex. 0 = pure mesh normal; 0.35 default; 1 = radial push. Limitation: elongated or
//                   very concave meshes get a slightly uneven width at the tips.
// Single Pass Instanced: instance id + stereo output are set up and the eye position comes from GetCameraPositionWS().
Shader "FarmSide/OutlineHull"
{
    Properties
    {
        [HDR] _OutlineColor ("Outline Color", Color) = (0, 0.9, 1, 1)
        _OutlineWidth ("Outline Width (world units)", Float) = 0.004
        _DistanceScale ("Distance Scale (0 world width, 1 screen width)", Range(0, 1)) = 0
        _ReferenceDistance ("Reference Distance (m)", Float) = 2
        _SmoothBlend ("Smooth Normal Blend (hard edge fix)", Range(0, 1)) = 0.35
        _OutlineCenter ("Outline Center (object space)", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Name "OutlineHull"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Front
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _OutlineColor;
                float _OutlineWidth;
                float _DistanceScale;
                float _ReferenceDistance;
                float _SmoothBlend;
                float4 _OutlineCenter;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                // smoothed push direction (object space): the mesh normal blended with the radial direction from the centre
                float3 radial = input.positionOS.xyz - _OutlineCenter.xyz;
                float3 dirOS = lerp(input.normalOS, radial * rsqrt(max(dot(radial, radial), 1e-8)), _SmoothBlend);
                float3 dirWS = normalize(TransformObjectToWorldNormal(dirOS));   // handles non-uniform scale

                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float distanceToEye = distance(GetCameraPositionWS(), positionWS);
                float width = _OutlineWidth * lerp(1.0, distanceToEye / max(_ReferenceDistance, 0.01), _DistanceScale);

                output.positionCS = TransformWorldToHClip(positionWS + dirWS * width);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                return half4(_OutlineColor.rgb, 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
