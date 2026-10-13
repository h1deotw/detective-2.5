// Screen-space outline - composite pass.
// Reads the RG mask (union of every OutlineTarget renderer: R = silhouette,
// G = its eye depth) and draws a constant-width outer contour as a 2D band
// around the union silhouette.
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
//
// The band used to be painted with ZTest Always over ANY background, including
// the floor the character stands on - that strip sat on top of the cast shadow
// at the feet, boiled there, and read as the shadow twitching together with the
// outline. Now the band is depth-occluded: where the scene in front of the band
// pixel is NEARER than the silhouette that contributed to it (_OutlineDepthClip
// margin), the strip is dropped, so the contour stops at the ground contact and
// the shadow stays clean.
Shader "Hidden/Noir/OutlineComposite"
{
    Properties
    {
        _OutlineColor("Outline Color", Color) = (0.04, 0.05, 0.06, 1)
        // Cases: 2.1 px base width; user requested a 2x thicker stroke, so the
        // default is now 4.2 px. Reach = width*0.5 + boil + 0.5 <= ~2.8, inside MAX_TAP.
        _OutlineWidth("Outline Width (px)", Range(0.5, 8)) = 4.2
        _OutlineBoilFps("Outline Boil FPS", Range(1, 24)) = 10
        _OutlineBoilAmount("Outline Boil Amount (px)", Range(0, 2)) = 0.35
        _OutlineBoilScale("Outline Boil Cell (px)", Range(2, 64)) = 14
        // Distance (m) by which the scene must be NEARER than the silhouette for
        // the band to be dropped at that pixel. The floor in front of an outlined
        // object is a few centimetres nearer per pixel on grazing angles, so 0.01
        // cuts the strip under the feet (measured: -12% of below-contact band with
        // width 4.2 px) while side contours against far background stay.
        _OutlineDepthClip("Outline Depth Clip (m)", Range(0, 0.5)) = 0.01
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
// Scene depth of the current frame, bound explicitly by the render feature
// (the active single-sample depth attachment; _CameraDepthTexture is not
// guaranteed to exist when post-processing is off). Used only when
// _NoirOutlineDepthValid is set, to occlude the band on the floor.
            TEXTURE2D(_NoirSceneDepth);
            SAMPLER(sampler_NoirSceneDepth);

            CBUFFER_START(UnityPerMaterial)
                half4 _OutlineColor;
                float _OutlineWidth;
                float _OutlineBoilFps;
                float _OutlineBoilAmount;
                float _OutlineBoilScale;
                float _OutlineDepthClip;
            CBUFFER_END

            #define MAX_TAP 4

            float _NoirOutlineCompositeOff;
            // 1 when the scene depth texture is bound and occlusion is allowed.
            float _NoirOutlineDepthValid;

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
                float grownDepth = 0.0;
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
                        float2 tap = SAMPLE_TEXTURE2D(_NoirOutlineMask, sampler_NoirOutlineMask, uv + cell * texel).rg;

                        float contrib = tap.r * falloff;
                        if (contrib > grown)
                        {
                            grown = contrib;
                            // MSAA averages the mask: r = coverage, g = coverage * eyeDepth,
                            // so g / r recovers the silhouette eye depth even on edge samples.
                            grownDepth = tap.r > 1e-4 ? tap.g / tap.r : 0.0;
                        }
                        shrunk = min(shrunk, lerp(1.0, tap.r, falloff));
                    }
                }

                float outsideBand = grown * (1.0 - inside);
                float innerBand = inside * (1.0 - shrunk);
                float band = clamp(outsideBand + innerBand, 0.0, 1.0);

                if (band <= 0.0) discard;

                // Depth occlusion: drop the band where the scene behind it is NEARER
                // than the silhouette pixel it hangs off. The floor at the character's
                // feet is a few millimetres-to-centimetres closer than the feet pixel,
                // so the strip of contour that used to sit on top of the own shadow
                // disappears; contours against far background or geometry behind the
                // character are unaffected.
                if (_NoirOutlineDepthValid > 0.5 && grownDepth > 0.0)
                {
                    float sceneRaw = SAMPLE_TEXTURE2D(_NoirSceneDepth, sampler_NoirSceneDepth, uv).r;
                    float sceneDepth = LinearEyeDepth(sceneRaw, _ZBufferParams);
                    if (sceneDepth < grownDepth - _OutlineDepthClip)
                    {
                        band = 0.0;
                    }
                }

                if (band <= 0.0) discard;

                return half4(_OutlineColor.rgb, (half)band);
            }
            ENDHLSL
        }
    }

    Fallback Off
}