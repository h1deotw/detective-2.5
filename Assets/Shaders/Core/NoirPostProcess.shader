// Phase 4 - "Noir film" full-screen pass.
//
// One pass, five effects, exactly in the brief order:
//   Grain -> Chroma -> Vignette -> ColorGrade -> ColdTint -> out
//
// Why one shader instead of five Blit features: every extra full-screen pass
// costs a texture copy and a draw call. These effects are per-pixel and share
// the same UV, so folding them into a single Frag is free and keeps the
// pipeline at one blit. Slider values live in material floats, so the look
// can be tuned at runtime without recompiling - that is the phase-4 acceptance
// ("all sliders turn without a shader rebuild").
//
// Grain is stepped (SteppedTime), not per-frame noise: per-frame grain on a 60fps
// image reads as TV static and fights the deliberate 8-15fps "boil" of the rest of
// the style. The stepped clock re-rolls the grain cells 12 times a second, so it
// looks like film emulsion, not noise.
Shader "Hidden/Noir/PostProcess"
{
    Properties
    {
        // Grain: strength of the luminance noise added on top of the image.
        _GrainStrength("Grain Strength", Range(0, 1)) = 0.15
        // How long a grain cell holds still. 12 matches the brief default.
        _GrainFps("Grain FPS", Range(1, 30)) = 12
        // Size of one grain cell in pixels. Smaller = finer film stock.
        _GrainScale("Grain Cell (px)", Range(0.5, 8)) = 1.6

        // Chromatic aberration: radial RGB separation in pixels at the frame edge.
        _ChromaStrength("Chroma Strength", Range(0, 1)) = 0.15

        // Vignette: edge darkening.
        _VignetteStrength("Vignette Strength", Range(0, 1)) = 0.4
        _VignetteSoftness("Vignette Softness", Range(0.01, 1)) = 0.45

        // Cold tint: desaturate a bit and push the image toward blue-green.
        // Brief calls for saturation 0.75-0.85 and a blue-green shift; the tint
        // colour also carries the strength (lerp between grey and the tint).
        _ColdTeint("Cold Tint", Range(0, 1)) = 0.7
        _ColdSaturation("Cold Saturation", Range(0, 1)) = 0.8
        _ColdColor("Cold Color", Color) = (0.72, 0.86, 0.92, 1)

        // ColorGrade: exposure / contrast around mid-grey. Kept simple and neutral
        // by default so the pass does not double the Volume's ColorAdjustments;
        // the sliders exist so the grade can be dialled here if wanted.
        _GradeExposure("Grade Exposure", Range(-2, 2)) = 0
        _GradeContrast("Grade Contrast", Range(0, 2)) = 1

        // Retro (phase 3) folded in as the last stage of this pass - phase 8 merged
        // Grain + Vignette + Bayer into a single full-screen pass for performance.
        // _RetroXOn = 0.5+ enables it, so it can still be A/B toggled on its own.
        _RetroXOn("Retro On", Range(0, 1)) = 1
        _BitDepth("Bit Depth", Range(2, 32)) = 5
        _DitherStrength("Dither Strength", Range(0, 2)) = 1
        _SnapGrid("Snap Grid", Range(0, 1)) = 0
        _SnapResolution("Snap Resolution", Range(16, 480)) = 160

        // Sketch (phase 5) - rotoscope redraw on top of the finished picture.
        // Strength 0 = off (the clean task-3 outline look); 1 = full ink overlay.
        _SketchStrength("Sketch Strength", Range(0, 1)) = 0
        // Jitter amplitude of the ink line in pixels, stepped per frame step.
        _SketchJitter("Sketch Jitter (px)", Range(0, 4)) = 1.4
        // How often the jitter re-rolls. The brief's 12-15 fps rotoscope rhythm.
        _SketchFps("Sketch FPS", Range(4, 30)) = 13
        // Edge threshold: how strong a luminance edge must be to get ink. Higher
        // = fewer, bolder lines. Gated by edge strength, so flat areas never jitter.
        _SketchThreshold("Sketch Edge Threshold", Range(0.001, 1)) = 0.12
        // Break: chance a stroke segment is missing (hand-drawn gaps), 0..1.
        _SketchBreak("Sketch Break", Range(0, 1)) = 0.25
        // Ink darkness (blends the stroke colour onto the image).
        _SketchColor("Sketch Color", Color) = (0.03, 0.04, 0.05, 1)
        // Breath: whole-frame sub-pixel drift, its own slower clock.
        _BreathStrength("Breath Strength (px)", Range(0, 3)) = 0.15
        _BreathFps("Breath FPS", Range(2, 20)) = 6
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Overlay" }

        Pass
        {
            Name "NoirPostProcess"

            Cull Off
            ZWrite Off
            ZTest Always
            Blend Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/Shaders/Includes/SteppedTime.hlsl"

            // Bound by the render feature through the Blitter API.
            // sampler_LinearClamp comes with URP's Core.hlsl - do not redeclare it.
            TEXTURE2D_X(_BlitTexture);

            CBUFFER_START(UnityPerMaterial)
                float _GrainStrength;
                float _GrainFps;
                float _GrainScale;
                float _ChromaStrength;
                float _VignetteStrength;
                float _VignetteSoftness;
                float _ColdTeint;
                float _ColdSaturation;
                half4 _ColdColor;
                float _GradeExposure;
                float _GradeContrast;
                float _RetroXOn;
                float _BitDepth;
                float _DitherStrength;
                float _SnapGrid;
                float _SnapResolution;
                float _FilmOff;
                float _SketchStrength;
                float _SketchJitter;
                float _SketchFps;
                float _SketchThreshold;
                float _SketchBreak;
                half4 _SketchColor;
                float _BreathStrength;
                float _BreathFps;
            CBUFFER_END

            // Debug switch for A/B captures in a single frame (same idea as the
            // outline composite): 1 = bypass the whole effect.
            float _NoirPostOff;

            struct Attributes
            {
                uint vertexID : SV_VertexID;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionCS = GetFullScreenTriangleVertexPosition(input.vertexID);
                o.uv = GetFullScreenTriangleTexCoord(input.vertexID);
                return o;
            }

            // Cheap 2D hash. Same one as the outline composite, so all the stepped
            // noise in the project shares one flavour.
            float2 NoirHash22(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * float3(0.1031f, 0.1030f, 0.0973f));
                p3 += dot(p3, p3.yzx + 33.33f);
                return frac((p3.xx + p3.yz) * p3.zy);
            }

            float Luma(float3 c)
            {
                return dot(c, float3(0.2126f, 0.7152f, 0.0722f));
            }

            // Rotoscope edge from the finished colour image: a Sobel-ish gradient
            // of luminance. Two radii (near 1 px, far 2 px) summed - the far term
            // is a cheap Difference-of-Gaussians, so wide soft gradients pick up a
            // line too, exactly like a traced drawing thickens a soft form.
            float SketchEdge(float2 uv, float2 texel)
            {
                float c = Luma(SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv).rgb);
                float l = Luma(SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv - float2(texel.x, 0)).rgb);
                float r = Luma(SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv + float2(texel.x, 0)).rgb);
                float d = Luma(SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv - float2(0, texel.y)).rgb);
                float u = Luma(SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv + float2(0, texel.y)).rgb);
                float near = abs(l - r) + abs(d - u);

                float2 t2 = texel * 2.0f;
                float l2 = Luma(SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv - float2(t2.x, 0)).rgb);
                float r2 = Luma(SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv + float2(t2.x, 0)).rgb);
                float d2 = Luma(SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv - float2(0, t2.y)).rgb);
                float u2 = Luma(SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv + float2(0, t2.y)).rgb);
                float far = abs(l2 - r2) + abs(d2 - u2);

                return near + far * 0.5f;
            }

            // Classic 4x4 ordered-dither matrix, normalised to 0..1.
            float Bayer4(float2 pix)
            {
                int x = (int)fmod(pix.x, 4.0f);
                int y = (int)fmod(pix.y, 4.0f);
                const float m[16] =
                {
                     0.0f,  8.0f,  2.0f, 10.0f,
                    12.0f,  4.0f, 14.0f,  6.0f,
                     3.0f, 11.0f,  1.0f,  9.0f,
                    15.0f,  7.0f, 13.0f,  5.0f
                };
                return m[y * 4 + x] / 16.0f;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                if (_NoirPostOff > 0.5)
                {
                    return SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, input.uv);
                }

                float2 uv = input.uv;
                float2 res = max(_ScaledScreenParams.xy, float2(1.0, 1.0));
                float2 texel = 1.0f / res;

                // --- Breath: whole-frame sub-pixel drift on its own slow clock. ---
                // A hand-traced frame never sits perfectly still; this is the "boil"
                // of a rotoscope on a 6 fps rhythm, not a per-frame shake.
                if (_BreathStrength > 0.0001f)
                {
                    float2 bShift = NoirHash22(float2(SteppedIndex(_BreathFps), 3.7f)) - 0.5f;
                    uv += bShift * _BreathStrength * texel;
                }

                // Opt-in PSX grid snap (off by default): quantise the sample UV so
                // the whole image wobbles like a console raster.
                if (_SnapGrid > 0.5f)
                {
                    float grid = max(_SnapResolution, 16.0f);
                    uv = floor(uv * grid) / grid;
                }

                // --- 1. Chroma: sample RGB with a small radial offset. ---
                // Chromatic aberration grows toward the edges (lens behaviour), so
                // the offset is scaled by the distance from screen centre.
                // --- 1. Chroma: sample RGB with a small radial offset. ---
                // Chromatic aberration grows toward the edges (lens behaviour), so
                // the offset is scaled by the distance from screen centre.
                float2 center = uv - 0.5;
                float2 dir = center * 2.0;
                float2 chromaOffset = dir * (_ChromaStrength * 0.01f);
                float3 colBase;
                colBase.r = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv + chromaOffset).r;
                colBase.g = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv).g;
                colBase.b = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv - chromaOffset).b;
                float3 col = colBase;

                if (_FilmOff < 0.5f)
                {
                    // --- 2. ColorGrade: exposure then contrast around mid-grey. ---
                    col = col * exp2(_GradeExposure);
                    col = (col - 0.5f) * _GradeContrast + 0.5f;

                    // --- 3. ColdTint: desaturate and pull toward blue-green. ---
                    float lumaFilm = Luma(col);
                    col = lerp(lumaFilm.xxx, col, _ColdSaturation);
                    col = lerp(col, col * _ColdColor.rgb + _ColdColor.rgb * 0.12f, _ColdTeint);

                    // --- 4. Grain: stepped luminance noise. ---
                    // The cell grid is hashed per stepped step, so a cell holds its
                    // value for 1/fps seconds and then jumps - no per-frame crawl.
                    float2 grainUV = floor(uv * res / max(_GrainScale, 0.5f)) + SteppedShift(_GrainFps);
                    float2 grain = NoirHash22(grainUV);
                    float noise = (grain.x - 0.5f) * 2.0f;
                    col += noise * _GrainStrength;

                    // --- 5. Vignette: darken the frame edges. ---
                    float vig = 1.0f - dot(center, center) * (2.0f / max(_VignetteSoftness, 0.01f));
                    vig = saturate(vig);
                    col *= lerp(1.0f, vig, _VignetteStrength);
                }
                else
                {
                    // Плёночный слой выключен - оставляем только хроматическую аберрацию.
                    col = colBase;
                }

                // --- 6. Retro (phase 3): posterise + Bayer dither. ---
                // Dither runs before the quantiser (that is the only order that
                // removes banding). Kept last so the printed 90s texture sits on
                // top of the finished film image.
                if (_RetroXOn > 0.5f)
                {
                    float depth = max(_BitDepth, 1.0f);
                    float bayer = Bayer4(uv * res) - 0.5f;
                    col += bayer * (_DitherStrength / depth);
                    col = floor(col * depth + 0.5f) / depth;
                }

                // --- 7. Sketch (phase 5): rotoscope redraw on top of the finished film. ---
                // Edges are found on the graded image, then the ink line is jittered
                // per stepped frame AND gated by edge strength, so flat areas stay
                // perfectly still (the brief's "jitter bound to the edges"). Breaks
                // punch hand-drawn gaps into the stroke.
                if (_SketchStrength > 0.0001f)
                {
                    float edge = SketchEdge(uv, texel);
                    float edgeMask = smoothstep(_SketchThreshold, _SketchThreshold * 2.0f, edge);

                    // Jitter: offset the ink sample by up to _SketchJitter px, but the
                    // offset only applies where there is an edge, so flat tones do not
                    // crawl. Re-rolls once per stepped frame.
                    float2 jitterRnd = NoirHash22(float2(SteppedIndex(_SketchFps), 11.3f)) - 0.5f;
                    float2 jitter = jitterRnd * _SketchJitter * texel * edgeMask;
                    float edgeJ = SketchEdge(uv + jitter, texel);
                    float ink = smoothstep(_SketchThreshold, _SketchThreshold * 2.0f, edgeJ) * edgeMask;

                    // Breaks: hash the stepped cell; below _SketchBreak the stroke is
                    // missing for this step (a gap in the traced line).
                    float2 cell = floor(uv * res / 6.0f) + SteppedShift(_SketchFps);
                    float brk = NoirHash22(cell).x;
                    ink *= step(_SketchBreak, brk);

                    col = lerp(col, _SketchColor.rgb, saturate(ink) * _SketchStrength);
                }

                return half4(saturate(col), 1.0f);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
