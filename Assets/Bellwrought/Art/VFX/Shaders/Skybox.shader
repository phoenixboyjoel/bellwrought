// Bellwrought — the sky over both rooms (R-043, Wave E lane E5). Original, generated, no imported cubemap.
//
// WHY A SHADER AND NOT A TEXTURE. R-043: "neither arena has a sky, a ceiling, or an exterior, and a low camera will
// show it". At D-024a's pose the top of the frame is 21.8 deg above horizontal at rest and 48.8 deg at the look-up
// limit, so between a third and four fifths of the frame points at whatever is up there. The cloister had
// `RenderSettings.skybox = null` and photographed as flat (0.192, 0.302, 0.475) — Unity's default blue. Morrowfang had
// Unity's built-in Default-Skybox, which is a physically-plausible clear noon sky and belongs to a different game.
// Section 11.6 names Morrowfang's colour language as "old brass and sickly amber"; neither of those is a blue sky.
//
// A three-stop vertical gradient with a directional horizon glow is enough, it costs one dependent texture read of
// nothing at all, it needs no bake, and every value in it is authored by SkyGenerator rather than downloaded. It
// deliberately draws NO sun disc: the glow is a wide band toward the key light's azimuth, which reads as a low sun
// behind haze without committing to a disc that would have to agree with a light the scene can move.
//
// It is not a fog and not a mask. Nothing in front of the horizon is hidden by it; it only fills the pixels that had
// nothing in them, which before this change were Unity's clear colour.
Shader "Bellwrought/Skybox"
{
    Properties
    {
        // ShaderLab has no [Tooltip]; the meanings live here. (It parses the attribute list itself and a C# attribute
        // is a syntax error, which is how this file first failed to compile.)
        //   _HorizonFalloff  higher = the horizon band stays low and the zenith takes the frame
        //   _GlowAzimuth     compass bearing of the glow, degrees clockwise from +Z, matching Unity yaw
        //   _GlowTightness   higher = a tighter glow around that bearing
        //   _GlowHeight      angular half-height of the glow band, as a fraction of the vertical hemisphere
        _Zenith ("Zenith", Color) = (0.055, 0.060, 0.080, 1)
        _Horizon ("Horizon", Color) = (0.42, 0.33, 0.18, 1)
        _Ground ("Below horizon", Color) = (0.030, 0.027, 0.024, 1)
        _HorizonFalloff ("Horizon falloff", Range(0.2, 8)) = 1.35
        _GroundFalloff ("Ground falloff", Range(0.2, 8)) = 2.2
        _GlowColor ("Horizon glow", Color) = (0.55, 0.36, 0.12, 1)
        _GlowAzimuth ("Glow azimuth", Range(0, 360)) = 25
        _GlowTightness ("Glow tightness", Range(1, 24)) = 5
        _GlowHeight ("Glow height", Range(0.02, 1)) = 0.22
        _Exposure ("Exposure", Range(0, 4)) = 1
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off ZWrite Off

        Pass
        {
            Name "BellwroughtSkybox"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float4 _Zenith;
            float4 _Horizon;
            float4 _Ground;
            float _HorizonFalloff;
            float _GroundFalloff;
            float4 _GlowColor;
            float _GlowAzimuth;
            float _GlowTightness;
            float _GlowHeight;
            float _Exposure;

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 directionOS : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                // Unity draws the skybox mesh centred on the camera, so the object-space vertex IS the view ray.
                output.directionOS = input.positionOS.xyz;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 dir = normalize(input.directionOS);

                float above = saturate(dir.y);
                float below = saturate(-dir.y);
                float3 sky = lerp(_Horizon.rgb, _Zenith.rgb, pow(above, _HorizonFalloff));
                float3 ground = lerp(_Horizon.rgb, _Ground.rgb, pow(below, _GroundFalloff));
                float3 colour = lerp(ground, sky, step(0.0, dir.y));

                // A wide, soft band toward one bearing: a low sun behind haze, never a disc.
                // Not named 'radians': that is an HLSL intrinsic and shadowing it is asking for a compile surprise.
                float glowRad = _GlowAzimuth * (3.14159265 / 180.0);
                float2 bearing = float2(sin(glowRad), cos(glowRad));
                float2 flat2 = float2(dir.x, dir.z);
                float flatLength = max(length(flat2), 1e-4);
                float alignment = saturate(dot(flat2 / flatLength, bearing));
                float band = exp(-(dir.y / max(_GlowHeight, 1e-3)) * (dir.y / max(_GlowHeight, 1e-3)));
                colour += _GlowColor.rgb * pow(max(alignment, 1e-4), _GlowTightness) * band;

                return half4(colour * _Exposure, 1.0);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
