// Bellwrought — D-016 readability outline (see Scripts/UI/Rendering/OutlineRendererFeature.cs for why it exists).
// A full-screen pass over the camera colour that darkens pixels sitting on a depth or normal discontinuity. Roberts
// cross on both buffers: depth catches silhouettes against the arena, normals catch creases inside one. The line is a
// VALUE edge, never a hue, so it survives a dark floor and any colour-vision preset.
//
// WAVE E (E5) FIXED A DEFECT THAT ONLY A LOW CAMERA COULD EXPOSE, and it is the reason both rooms photographed with a
// black floor at the D-024a pose. The depth test compared a SCREEN-SPACE depth gradient against a fixed threshold with
// no term for how the surface is tilted away from the viewer. The per-pixel relative depth gradient across a locally
// flat surface is |dd|/d = 2*dphi*cot(alpha), where alpha is the angle between the view ray and the surface plane and
// dphi = 2 * thickness * fov / height. At the shipped 1.4 px / 58 deg / 1080 that is dphi = 1.437e-3 rad, so the test
//     2 * cot(alpha) * 1.437e-3 >= 0.006
// fires for every alpha below 25.6 deg. Under the old 52 deg camera the floor was never seen that shallowly and the
// bug was invisible; at a 2.24 m eye the floor IS the frame, and the pass filled it with _OutlineColor. Measured in
// E1's stills: the black regions read (10, 9, 8) in BOTH rooms, which is (0.04, 0.035, 0.03) * 255 -- this colour,
// byte for byte, not a lighting value. The same floor photographed at pitch 56 deg (courtyard_06) read (80..114).
//
// The fix is one multiply: scale the measured gradient by how face-on the surface is. For a plane, |dd|/d * sin(alpha)
// is ~2*dphi regardless of alpha, so a flat surface can never self-edge at any view angle, while a real silhouette --
// where the depth jump comes from a DIFFERENT surface, not from the slope of this one -- is still one to three orders
// of magnitude over the threshold and draws exactly as before. dot(normal, viewDir) is sin(alpha), so it is the term.
Shader "Bellwrought/Outline"
{
    Properties
    {
        _OutlineColor ("Outline Colour", Color) = (0.04, 0.035, 0.03, 1)
        _OutlineThickness ("Thickness (px @1080p)", Range(0.5, 4)) = 1.4
        _DepthThreshold ("Depth Threshold", Range(0.0002, 0.05)) = 0.006
        _NormalThreshold ("Normal Threshold", Range(0.05, 1)) = 0.42
        _FadeDistance ("Fade Distance (m)", Float) = 20
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        ZTest Always ZWrite Off Cull Off

        Pass
        {
            Name "BellwroughtOutline"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareNormalsTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float4 _OutlineColor;
            float _OutlineThickness;
            float _DepthThreshold;
            float _NormalThreshold;
            float _FadeDistance;

            // Reference height the thickness is authored at; scale with the actual target so 4K keeps the same weight.
            static const float kReferenceHeight = 1080.0;

            float SampleEyeDepth(float2 uv)
            {
                return LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                half4 source = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv);

                float scale = max(1.0, _ScreenParams.y / kReferenceHeight);
                float2 texel = _OutlineThickness * scale * float2(1.0 / _ScreenParams.x, 1.0 / _ScreenParams.y);

                // Roberts cross: two diagonals is enough for a 1-2 px line and half the taps of a full Sobel.
                float2 uv0 = uv + float2(-texel.x, -texel.y);
                float2 uv1 = uv + float2( texel.x,  texel.y);
                float2 uv2 = uv + float2(-texel.x,  texel.y);
                float2 uv3 = uv + float2( texel.x, -texel.y);

                float rawCentre = SampleSceneDepth(uv);
                float d0 = SampleEyeDepth(uv0);
                float d1 = SampleEyeDepth(uv1);
                float d2 = SampleEyeDepth(uv2);
                float d3 = SampleEyeDepth(uv3);
                float centre = LinearEyeDepth(rawCentre, _ZBufferParams);

                // Relative to the surface's own distance: a 1 cm step reads as an edge up close and not at 20 m.
                float depthEdge = (abs(d1 - d0) + abs(d3 - d2)) / max(centre, 0.001);

                float3 n0 = SampleSceneNormals(uv0);
                float3 n1 = SampleSceneNormals(uv1);
                float3 n2 = SampleSceneNormals(uv2);
                float3 n3 = SampleSceneNormals(uv3);
                float3 na = n1 - n0;
                float3 nb = n3 - n2;
                float normalEdge = sqrt(dot(na, na) + dot(nb, nb));

                // How face-on this pixel's surface is: 1 = looking straight at it, ~0 = looking along it. This is
                // sin(alpha) for the alpha in the header, so multiplying by it removes the slope from the gradient and
                // leaves only genuine discontinuities. A pixel with no usable normal (the sky, where the prepass wrote
                // nothing) falls back to 1 and therefore behaves exactly as it did before this change.
                float3 nCentre = SampleSceneNormals(uv);
                float nLength = length(nCentre);
                float3 viewDirWS = normalize(GetCameraPositionWS() - ComputeWorldSpacePosition(uv, rawCentre, UNITY_MATRIX_I_VP));
                float facing = nLength > 1e-4 ? saturate(dot(nCentre / nLength, viewDirWS)) : 1.0;

                float depthMask = step(_DepthThreshold, depthEdge * facing);
                float normalMask = step(_NormalThreshold, normalEdge);
                // A normal crease only counts where the depth is continuous; otherwise a silhouette draws twice as thick.
                float edge = saturate(max(depthMask, normalMask * (1.0 - depthMask)));

                // Fade the line out with distance so the far wall stays clean.
                float fade = 1.0 - saturate((centre - _FadeDistance * 0.6) / max(_FadeDistance * 0.4, 0.001));
                edge *= fade * _OutlineColor.a;

                return half4(lerp(source.rgb, _OutlineColor.rgb, edge), source.a);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
