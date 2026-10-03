// Screen-space outline - composite pass.
// Reads the R8 mask (union of every OutlineTarget renderer) and draws a
// constant-width outer contour as a 2D band around the union silhouette.
//
// Why this cannot break at joints: the contour is a morphological dilation of
// a rasterized 2D mask, not an extruded 3D hull. The arm and the torso are one
// connected blob in mask space, so there is no seam to tear open - and because
// the dilation takes a diamond max, the band width is identical everywhere.
//
// Only the OUTER silhouette is drawn: `outside` covers background within the
// radius, `inner` covers mask pixels that touch background. Internal borders
// between two outlined parts (arm over torso) stay inside the mask and never
// produce a line, which matches the approved look.
Shader "Hidden/Noir/OutlineComposite"
{
    Properties
    {
        _OutlineColor("Outline Color", Color) = (0.04, 0.05, 0.06, 1)
        _OutlineWidth("Outline Width (px)", Range(0.5, 8)) = 2.1
        _OutlineBoilFps("Outline Boil FPS", Range(1, 24)) = 10
        _OutlineBoilAmount("Outline Boil Amount (px)", Range(0, 2)) = 0.35
        _OutlineBoilScale("Outline Boil Cell (px)", Range(2, 64)) = 14
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Overlay" }

        Pass
        {
            Name "NoirOutlineComposite"

            Cull Off
            ZWrite Off
            ZTest Always
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/Shaders/Includes/SteppedTime.hlsl"

            TEXTURE2D(_NoirOutlineMask);
            SAMPLER(sampler_NoirOutlineMask);

            CBUFFER_START(UnityPerMaterial)
                half4 _OutlineColor;
                float _OutlineWidth;
                float _OutlineBoilFps;
                float _OutlineBoilAmount;
                float _OutlineBoilScale;
            CBUFFER_END

            #define MAX_TAP 4

            float _NoirOutlineCompositeOff;

            struct Attributes
            {
                uint vertexID : SV_VertexID;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            // Fullscreen triangle, no mesh and no scene UV distortion.
            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionCS = GetFullScreenTriangleVertexPosition(input.vertexID);
                o.uv = GetFullScreenTriangleTexCoord(input.vertexID);
                return o;
            }

            // Cheap 2D hash - returns two independent values in [0,1).
            float2 NoirHash22(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * float3(0.1031f, 0.1030f, 0.0973f));
                p3 += dot(p3, p3.yzx + 33.33f);
                return frac((p3.xx + p3.yz) * p3.zy);
            }

half4 Frag(Varyings input) : SV_Target
                {
                    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                    // Отладочный выключатель для A/B-замеров в одном кадре.
                    if (_NoirOutlineCompositeOff > 0.5) discard;

                    float2 uv = input.uv;
                float2 texel = 1.0 / max(_ScaledScreenParams.xy, float2(1.0, 1.0));

                float inside = SAMPLE_TEXTURE2D(_NoirOutlineMask, sampler_NoirOutlineMask, uv).r;

                // Hand-drawn boil: quantize the noise to cells that stay put for a
                // whole step, then re-roll them on the stepped clock. Same trick as
                // SteppedTime - no per-frame crawl.
                float2 boilUV = floor(uv * (_ScaledScreenParams.xy / max(_OutlineBoilScale, 1.0))
                                      + SteppedShift(_OutlineBoilFps));
                float2 boil = NoirHash22(boilUV);

                float radius = _OutlineWidth * 0.5 + (boil.x - 0.5) * _OutlineBoilAmount;
                float2 tapJitter = (boil - 0.5) * _OutlineBoilAmount;

                // One pass, both extremes: max grows the silhouette outward, min
                // finds the pixels that touch the outside. Tap weight is a
                // sub-pixel falloff instead of a hard diamond, otherwise the
                // width quantises to whole pixels and steps like 0.8/1.4/2.0.
                float grown = 0.0;
                float shrunk = 1.0;
                float reach = radius + 0.5;

                [loop]
                for (int y = -MAX_TAP; y <= MAX_TAP; y++)
                {
                    [loop]
                    for (int x = -MAX_TAP; x <= MAX_TAP; x++)
                    {
                        float2 cell = float2(x, y) + tapJitter;
                        float dist = length(cell);
                        if (dist > reach) continue;

                        float falloff = saturate(reach - dist);
                        float m = SAMPLE_TEXTURE2D(_NoirOutlineMask, sampler_NoirOutlineMask, uv + cell * texel).r;

                        grown = max(grown, m * falloff);
                        shrunk = min(shrunk, lerp(1.0, m, falloff));
                    }
                }

                float outsideBand = grown * (1.0 - inside);
                float innerBand = inside * (1.0 - shrunk);
                float band = clamp(outsideBand + innerBand, 0.0, 1.0);

                if (band <= 0.0) discard;

                return half4(_OutlineColor.rgb, (half)band);
            }
            ENDHLSL
        }
    }

    Fallback Off
}