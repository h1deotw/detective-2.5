Shader "Noir/Core/NoirToon"
{
    Properties
    {
        [MainTexture] _BaseMap("Base Map", 2D) = "white" {}
        [MainColor] _BaseColor("Base Color", Color) = (0.72, 0.74, 0.75, 1)
        // >0 turns mesh UVs off: the texture tiles by world XZ with this many meters per tile.
        // Used by large ground planes so the tiling does not depend on object scale.
        _WorldUV("World UV Tile (m, 0 = mesh UVs)", Float) = 0

        [Header(Noir Palette)]
        _LightColor("Light Tint (cool)", Color) = (0.78, 0.82, 0.88, 1)
        _ShadowColor("Shadow (deep blue-black)", Color) = (0.078, 0.102, 0.118, 1)
        _RampMid("Mid -> Light Cut", Range(0, 1)) = 0.8
        _RampDeep("Deep -> Mid Cut", Range(0, 1)) = 0.22
        _MidLevel("Mid Step Value", Range(0.2, 0.9)) = 0.6

        [Header(Screentone)]
        [Toggle(_SCREENTONE_ON)] _ScreentoneOn("Screentone", Float) = 1
        _ToneScale("Dot Step (px)", Range(2, 24)) = 8
        _ToneCut("Dot Threshold", Range(0, 1)) = 0.15
        _ToneStrength("Screentone Strength", Range(0, 1)) = 0.55
        _ToneInkMax("Max Ink", Range(0, 1)) = 0.4
        _ToneDepth("Tone Depth", Range(0, 1)) = 0.5
        _ToneAngle("Screen Angle", Range(0, 180)) = 45
        _ToneMode("Tone Mode (0 hatch / 1 both / 2 dots)", Range(0, 2)) = 2

        [Header(Paper)]
        [Toggle(_PAPER_ON)] _PaperOn("Paper", Float) = 1
        _PaperScale("Paper Grain Scale", Range(20, 600)) = 220
        _PaperStrength("Paper Strength", Range(0, 1)) = 0.25
        _PaperTex("Paper Texture (optional)", 2D) = "white" {}

        [Header(Wet Surface)]
        // Wet asphalt/sheen. 0 = off (every older material keeps its exact look).
        // The highlight is a hard-edged streak broken up by world-space noise, not a
        // soft Blinn blob: on a painted surface a smooth highlight reads as plastic.
        _WetStrength("Wet Strength", Range(0, 1)) = 0
        _WetGloss("Wet Gloss", Range(8, 512)) = 96
        _WetTint("Wet Tint (sky)", Color) = (0.86, 0.92, 1.0, 1)
        _WetStreak("Wet Streak Noise (0 = uniform)", Range(0, 1)) = 0.65
        // How strongly warm point/spot lights (canopy lamps, interior) spill onto
        // the material. 0 keeps the flat two-light look of the older scenes.
        _AddLightStrength("Additional Light Spill", Range(0, 3)) = 1.2

        [Header(Ink Outline)]
        _OutlineColor("Outline Color", Color) = (0.04, 0.05, 0.06, 1)
        _OutlineWidth("Outline Width (px)", Range(0, 6)) = 2.2
        // Distance in meters at which the line has its nominal pixel width.
        // Closer than this the line gets FATTER (hand-inked: more surface to read),
        // farther away it thins down so the scene does not turn into a mesh of lines.
        _OutlineRefDist("Outline Reference Distance (m)", Range(0.5, 30)) = 6
        // Floor for the outline width. Small geometry (fingers, elbow joints, leaf
        // clusters) otherwise eats the contour completely where the extrusion
        // collapses. KEEP THIS VISIBLE: a sub-pixel floor does not draw a line, it
        // just produces a faint shimmer that reads as "the outline is broken".
        _OutlineMinWidth("Outline Min Width (px)", Range(0, 3)) = 1.2
        // Silhouette-shrink compensation. A back-face hull is the FAR surface, so
        // under perspective its silhouette is smaller than the real one and a thin
        // hull gets deleted by the depth test inside the body. These two values
        // describe the object (bounding radius, half depth) and let the shader
        // inflate the hull by exactly the amount that was missing. OutlineManager
        // feeds them from the renderer bounds; the defaults suit a human-sized mesh.
        _OutlineRadius("Outline Bound Radius (m)", Range(0, 8)) = 1.0
        _OutlineHalfDepth("Outline Bound Half Depth (m)", Range(0, 8)) = 0.25
        _OutlineShrinkCompensation("Outline Shrink Compensation", Range(0, 2)) = 1.0
        // View-space push toward the camera. Keeps the hull from sinking inside the
        // limb next to it, which is what tore the line at the elbow.
        _OutlineDepthBias("Outline Depth Bias (m)", Range(0, 0.2)) = 0.03
        [Toggle(_OUTLINE_OFF)] _OutlineOff("No Outer Hull (flat leaf cards)", Float) = 0
        _InkStrength("Ink Strength (inner edge)", Range(0, 1)) = 0.85
        _Jitter("Jitter (px)", Range(0, 4)) = 0.8
        [Toggle(_OUTLINE_CARVE)] _CarveOn("Edge Raggedness (off = clean line)", Float) = 0
        _EdgeNoise("Edge Raggedness", Range(0, 1)) = 0
        _BreakThreshold("Break Threshold (lower = more gaps)", Range(0, 1)) = 1
        _BreakFreq("Noise Frequency", Range(0.5, 30)) = 10
        _StepFps("Boil FPS", Range(4, 30)) = 8
        _StepHold("Steps Between Boil", Range(1, 6)) = 2

        [Header(Outline Animation)]
        // Width breathes between these two, driven by smooth noise on its own clock.
        // _PulseAmount = 0 falls back to _OutlineWidth, which is what keeps every
        // material created before this existed on exactly its previous look.
        _PulseMinWidth("Pulse Min Width (px)", Range(0, 6)) = 1.6
        _PulseMaxWidth("Pulse Max Width (px)", Range(0, 6)) = 2.6
        _PulseAmount("Pulse Amount", Range(0, 1)) = 0
        _PulseSpeed("Pulse Speed", Range(0, 2)) = 0.6
        // Variant phase offset. Objects already desync spatially because the noise is
        // sampled in world space; this only shifts the colour-temperature layer.
        _PulseSeed("Pulse Seed", Range(0, 100)) = 0
        // Ink density. The stroke is blended, not additive - additive would glow.
        _FillOpacity("Fill Opacity", Range(0, 1)) = 0.85
        // Master switch for the outer hull, driven from OutlineManager. A plain float
        // rather than a shader keyword on purpose: keywords would create an extra
        // variant for something that only ever changes colour-less on/off, and a float
        // keeps every variant on the SRP Batcher path.
        _OutlineOn("Outline Enabled", Range(0, 1)) = 1

        [Header(Rendering)]
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 2
        [Toggle(_ALPHATEST_ON)] _AlphaClip("Alpha Clipping", Float) = 0
        _Cutoff("Alpha Cutoff", Range(0, 1)) = 0.5
        _CutoutInk("Ink Along Cutout Edge", Range(0, 1)) = 0.55
        [Toggle(_UNLIT)] _Unlit("Unlit", Float) = 0
        [Toggle(_VERTEXCOLOR_ON)] _VertexColor("Vertex Color", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "UniversalMaterialType" = "Lit"
            "Queue" = "Geometry+1"
        }

        LOD 300

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        // Core.hlsl does NOT bring lighting: struct Light / GetMainLight live in RealtimeLights.hlsl
        // and ApplyShadowBias in Shadows.hlsl, both pulled in only by Lighting.hlsl.
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "Assets/Shaders/Includes/Noise.hlsl"
        #include "Assets/Shaders/Includes/SteppedTime.hlsl"
        #include "Assets/Shaders/Includes/Screentone.hlsl"
        #include "Assets/Shaders/Includes/Paper.hlsl"
        #include "Assets/Shaders/Includes/ToonCommon.hlsl"
        // NoirOutlinePass.hlsl is NOT included here on purpose: HLSLINCLUDE is prepended
        // to every pass, and the outline body must not leak into the lit or shadow passes.

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);
        TEXTURE2D(_PaperTex);
        SAMPLER(sampler_PaperTex);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            float _WorldUV;
            half _WetStrength;
            half _WetGloss;
            half4 _WetTint;
            half _WetStreak;
            half _AddLightStrength;
            half4 _BaseColor;
            half4 _LightColor;
            half4 _ShadowColor;
            half _RampMid;
            half _RampDeep;
            half _MidLevel;
            half _ScreentoneOn;
            half _Cull;
            half _ToneScale;
            half _ToneCut;
            half _ToneStrength;
            half _ToneInkMax;
            half _ToneDepth;
            half _ToneAngle;
            half _ToneMode;
            half _PaperOn;
            half _PaperScale;
            half _PaperStrength;
            float4 _PaperTex_ST;
            half4 _OutlineColor;
            float _OutlineWidth;
            float _OutlineRefDist;
            float _OutlineMinWidth;
            float _OutlineRadius;
            float _OutlineHalfDepth;
            float _OutlineShrinkCompensation;
            float _OutlineDepthBias;
            half _OutlineOff;
            half _InkStrength;
            float _Jitter;
            float _BreakThreshold;
            half _EdgeNoise;
            float _BreakFreq;
            float _StepFps;
            half _StepHold;
            half _Cutoff;
            float _CutoutInk;
            float _PulseMinWidth;
            float _PulseMaxWidth;
            half _PulseAmount;
            half _PulseSpeed;
            half _PulseSeed;
            half _FillOpacity;
            half _OutlineOn;
        CBUFFER_END

        // ---- Scene lamps (canopy lights, shop windows).
        // Not URP additional lights: the noir look needs a hard-edged, stepped pool
        // of warm light, and the Forward+ cluster list is per-object invisible here
        // (GetAdditionalLightsCount() returns 0, so nothing could be sampled).
        // A tiny fixed global array is deterministic, works in every renderer and
        // stays outside UnityPerMaterial so it is pushed once for the whole scene.
        #define NOIR_LAMP_MAX 8
        float4 _LampPos[NOIR_LAMP_MAX];   // xyz = world position, w = pool radius (m)
        float4 _LampColor[NOIR_LAMP_MAX]; // rgb = colour, a = intensity
        half _LampCount;

        ENDHLSL

        // ------------------------------------------------- ink outline pass
        // Cull Front (BACK faces) is the ONLY order-independent correct choice here,
        // and the reason is worth writing down so it is never "optimised" again:
        //
        // The lit pass writes depth. This pass draws the back faces pushed away
        // from the camera, with ZTest LEqual, so wherever the body already covers
        // the pixel the depth test throws the hull away and only the part sticking
        // out past the real silhouette survives - that is the contour. This holds
        // no matter whether this pass is drawn before or after the lit pass.
        //
        // Cull Back (front faces) was measured and DOES NOT work in this project:
        // the outline pass is submitted AFTER NoirForwardLit, so an expanded
        // front-face hull paints ink over the entire body and the lit pass never
        // gets a chance to overwrite it. Verified with a magenta debug colour:
        // the body turned magenta in a blob ~28 px across at 2.5 m, which is not a
        // 3 px contour. Front faces are unusable here.
        //
        // Known limit of a back-face hull: its silhouette shrinks as the camera
        // closes in, because the back surface is further away and therefore
        // projects smaller than the front one. At 2.5 m on the player that shrink
        // is ~42 px - far more than the 3 px line, which is why the contour used
        // to thin out and vanish. The compensation for this lives in
        // NoirOutlinePass.hlsl and is driven by _OutlineRadius / _OutlineHalfDepth,
        // which OutlineManager feeds from the renderer bounds.
        //
        // ZWrite Off on purpose: this project has Depth Texture ON
        // (m_RequireDepthTexture), and a pass that writes depth corrupts the
        // depth buffer that DOF / blur / SSAO read.
        Pass
        {
            Name "NoirOutline"
            Tags { "LightMode" = "SRPDefaultUnlit" }

            Cull Front
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex OutlineVertex
            #pragma fragment OutlineFragment
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma shader_feature_local _OUTLINE_CARVE
            #pragma shader_feature_local _OUTLINE_OFF
            #pragma multi_compile_instancing
            #include "Assets/Shaders/Includes/NoirOutlinePass.hlsl"
            ENDHLSL
        }

        // ------------------------------------------------------------------ main lit pass
        Pass
        {
            Name "NoirForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            Cull [_Cull]
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma vertex LitVertex
            #pragma fragment LitFragment
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma shader_feature_local _SCREENTONE_ON
            #pragma shader_feature_local _PAPER_ON
            #pragma shader_feature_local _UNLIT
            #pragma shader_feature_local _VERTEXCOLOR_ON
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            struct LitAttributes
            {
                float4 positionOS : POSITION;
                float3 normalOS  : NORMAL;
                float2 uv        : TEXCOORD0;
                #if defined(_VERTEXCOLOR_ON)
                    float4 color : COLOR;
                #endif
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct LitVaryings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                #if defined(_VERTEXCOLOR_ON)
                    float4 color : TEXCOORD3;
                #endif
                float fogFactor   : TEXCOORD4;
                UNITY_VERTEX_OUTPUT_STEREO
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            LitVaryings LitVertex(LitAttributes input)
            {
                LitVaryings output = (LitVaryings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                VertexPositionInputs positionInputs = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normalInputs = GetVertexNormalInputs(input.normalOS);

                output.positionCS = positionInputs.positionCS;
                output.positionWS = positionInputs.positionWS;
                output.normalWS = normalInputs.normalWS;
                output.uv = _WorldUV > 0.0001 ? positionInputs.positionWS.xz / _WorldUV : TRANSFORM_TEX(input.uv, _BaseMap);

                #if defined(_VERTEXCOLOR_ON)
                    output.color = input.color;
                #endif

                output.fogFactor = ComputeFogFactor(positionInputs.positionCS.z);
                return output;
            }

            half4 LitFragment(LitVaryings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                // SV_POSITION in the fragment stage is already the framebuffer pixel coordinate -
                // every procedural pattern of the look is drawn here, never in UV.
                float2 screenPx = input.positionCS.xy;
                float2 screenUV = screenPx / _ScreenParams.xy;

                half4 baseSample = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                #if defined(_ALPHATEST_ON)
                    clip(baseSample.a - _Cutoff);
                #endif

                half3 albedo = baseSample.rgb * _BaseColor.rgb;
                #if defined(_VERTEXCOLOR_ON)
                    albedo *= input.color.rgb;
                #endif

                // Объявлено здесь, а не ниже: разворот нормали для двусторонней
                // листвы тоже нужен в векторе к камере.
                float3 viewDirWS = GetWorldSpaceNormalizeViewDir(input.positionWS);

                float3 normalWS = normalize(input.normalWS);

                // Two-sided foliage: leaves are flat cards, and roughly half of them face
                // AWAY from the sun. Their normal points backwards, so dot(N, L) is
                // negative, they fall into the shadow step, and the tree turns into a
                // black blob with no visible leaf colour. Flip the normal to whichever
                // side the camera is on so both faces of a card receive the same light.
                #if !defined(_UNLIT)
                    if (_Cull < 0.5)
                    {
                        if (dot(normalWS, viewDirWS) < 0.0) normalWS = -normalWS;
                    }
                #endif

                #if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE) || defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                    Light mainLight = GetMainLight(shadowCoord);
                #else
                    Light mainLight = GetMainLight();
                #endif

                #if defined(_UNLIT)
                    half light = 1.0;
                #else
                    float ndotl = saturate(dot(normalWS, mainLight.direction));
                    half light = NoirLightLevel(ndotl, _RampMid, _RampDeep, mainLight.shadowAttenuation, _MidLevel);
                #endif

                half3 color = albedo * lerp(_ShadowColor.rgb, _LightColor.rgb, light);

                // ---- Warm spill from the scene lamps (canopy lamps, shop windows).
                // Not a clean disc: the distance is squeezed along X and stretched along Z
                // so the pool repeats the shape of a tube fixture, and a world-space noise
                // tears up both the edge and the middle. A perfect circle reads as a dry
                // patch on the asphalt rather than as light.
                #if !defined(_UNLIT)
                    if (_AddLightStrength > 0.001)
                    {
                        int lampCount = (int)clamp(_LampCount, 0.0, (float)NOIR_LAMP_MAX);
                        [loop] for (int li = 0; li < lampCount; li++)
                        {
                            float4 lampPos = _LampPos[li];
                            float4 lampCol = _LampColor[li];
                            float3 rel = lampPos.xyz - input.positionWS;
                            // Squeeze along Z: the pool becomes a narrow vertical
                            // streak on the ground (a wet-asphalt reflection), not a disc.
                            // Y is squeezed too, otherwise the fixture height alone
                            // eats most of the falloff and the ground never lights up.
                            rel.x *= 1.30;
                            rel.z *= 0.70;
                            rel.y *= 0.45;
                            float lampDist = max(length(rel), 0.0001);

                            // The rim must not read as a circle. A low-frequency noise
                            // (period ~4 m) moves the radius itself, so the pool outline
                            // wanders in and out instead of describing a perfect disc.
                            float rimNoise = valueNoise2(input.positionWS.xz * 0.17 + float2(li * 5.1, li * 9.7));
                            float poolRadius = max(lampPos.w, 0.01) * lerp(0.50, 0.72, rimNoise);
                            float distTerm = saturate(1.0 - lampDist / poolRadius);

                            // Soft falloff: the toon ramp would put a hard isophote ring
                            // exactly at the radius, which is what reads as a "circle".
                            float lampAtten = distTerm * distTerm * (3.0 - 2.0 * distTerm);

                            // Painted, uneven pool: dirt and puddles cut the lit area into
                            // patches, so the light never turns into a flat bright disc.
                            float poolNoise = valueNoise2(input.positionWS.xz * 1.3 + float2(li * 13.7, li * 7.3));
                            lampAtten *= lerp(0.35, 1.0, poolNoise);

                            // High-frequency glint along X, long along Z: the wet asphalt
                            // gives back a broken vertical smear of light.
                            float glint = valueNoise2(input.positionWS.xz * float2(7.5, 1.1) + float2(li * 3.3, li * 2.1));
                            lampAtten *= lerp(0.30, 1.0, glint);

                            float3 lampDir = rel / lampDist;
                            float lampNdotL = saturate(dot(normalWS, lampDir));
                            half lampLevel = saturate(lampAtten) * saturate(lampNdotL * 1.35);

                            // Mix a warm tint into the already lit colour. Adding
                            // albedo * intensity turned the pool white and dry; a lerp keeps
                            // the asphalt texture and only pushes it toward lamp colour.
                            // Weak by design, and it mostly lives on wet surfaces: on dry
                            // ground the light barely tints anything.
                            float lampPower = saturate(lampCol.a * _AddLightStrength * 0.30);
                            lampPower *= saturate(0.25 + _WetStrength * 1.2);
                            // The pool may lift the surface, not just tint it: a little
                            // lamp colour is added on top of the lit albedo so the centre
                            // of the pool is clearly brighter and warmer than the rim.
                            float3 poolCol = albedo * lampCol.rgb * 1.45;
                            color = lerp(color, poolCol, lampLevel * lampPower);
                        }
                    }
                #endif

                // ---- Wet surface highlight (road, apron, puddles).
                // It reads as wet, not plastic, because the highlight is broken into
                // world-space streaks and keeps the hard step of the rest of the look.
                // _WetStrength = 0 on every other material, so the branch is never taken
                // for the rest of the scene.
                if (_WetStrength > 0.001)
                {
                    float3 halfDirWS = normalize(mainLight.direction + viewDirWS);
                    float specRaw = pow(saturate(dot(normalWS, halfDirWS)), max(_WetGloss, 1.0));
                    float specStep = smoothstep(0.45, 0.60, specRaw);
                    float fres = pow(1.0 - saturate(dot(normalWS, viewDirWS)), 5.0);
                    float streakMask = lerp(1.0, smoothstep(0.30, 0.78, valueNoise2(input.positionWS.xz * 0.42)), _WetStreak);
                    float wetTerm = (specStep * mainLight.shadowAttenuation + fres * 0.35) * streakMask;
                    color += _WetTint.rgb * wetTerm * _WetStrength;
                }

                // ---- Screentone in the MIDDLE step only. This is what a screentone
                // screen is FOR. The mistakes it replaces:
                //  - a smooth light ramp also painted the lit step (dirt on light);
                //  - a ramp from the deep step painted lines on the near-black shadow,
                //    and black lines on black read as stripes, not as tone.
                // Three tones give the tone its own band to live in:
                //   deep (0)         solid, no pattern
                //   middle (_MidLevel)  halftone dots   <- the only patterned band
                //   light (1)        clean, no pattern
                // light is exactly one of {0, _MidLevel, 1}, so the band test is a
                // plain threshold against _MidLevel.
                //
                // DOTS, not hatching. Diagonal hatch lines on a mid value read as
                // stripes every single time, no matter how light they are made -
                // the eye latches onto a continuous 45 degree line. A dot grid has
                // no direction to follow, so it reads as a tone. _ToneMode = 2.
                #if defined(_SCREENTONE_ON)
                    float inMidStep = step(0.001, light) * (1.0 - step(_MidLevel + 0.001, light));
                    float toneStrength = _ToneStrength * inMidStep;
                    float ink = ScreentoneInk(toneStrength, _ToneInkMax);
                    // mode is passed through as-is: 0 hatch, 1 hatch+dots, 2 dots only.
                    float tone = Screentone(screenPx, _ToneMode, radians(_ToneAngle), _ToneScale, ink);
                    tone = ScreentoneCut(tone, _ToneCut) * inMidStep;

                    // A tone must READ AS TONE. Lerping straight to _ShadowColor at a
                    // high weight painted near-black marks on the mid step, and on a
                    // mid value those read as dirt, not as shading - the exact thing
                    // a screentone is supposed to replace.
                    //
                    // So the ink only darkens the surface by _ToneDepth towards the
                    // shadow, keeping the rest of the current colour. Two independent
                    // controls fall out of that:
                    //   _ToneInkMax - how much of the area is covered (dot size)
                    //   _ToneDepth  - how dark one covered pixel gets
                    // Set them together too high and the mid step turns black again.
                    half3 toneTarget = lerp(_ShadowColor.rgb, color, 1.0 - _ToneDepth);
                    color = lerp(color, toneTarget, tone);
                #endif

                // ---- Inner half of the ink contour, drawn LAST so it stays solid black.
                // The hull pass physically CANNOT grow the line inwards: its back faces
                // are hidden behind the object, so only the outside half survives the
                // depth test. The inward half is drawn here instead - a band derived
                // from the screen-space derivative of N.V, which keeps a constant pixel
                // width on ANY geometry and swells where the noise is high.
                //
                // The `graze` gate is mandatory, not decoration: the band is driven by
                // fwidth(N.V), and fwidth also spikes at every HARD NORMAL SEAM - the
                // edges of a crate, the seams of a skinned mesh. Without the gate those
                // seams get a full-width band and the model grows a second contour
                // straight through its middle. The gate keeps the ink only where the
                // surface is genuinely turning away from the camera, i.e. the silhouette.
                float lineClock = SteppedHold(_StepFps, _StepHold);
                float facing = saturate(abs(dot(normalWS, viewDirWS)));
                float graze = 1.0 - smoothstep(0.10, 0.30, facing);
                float inkNoise = valueNoise2(screenPx * 0.09 + lineClock * 13.7);
                // Same story as the hull: 0.6 + 1.6*noise swung this band almost fourfold
                // in screen space, so the inner half of the line arrived in thick patches.
                float fineInk = valueNoise2(screenPx * 0.31 + lineClock * 4.7) * 0.45 + inkNoise * 0.55;
                float inkWidth = max(fwidth(facing) * _OutlineWidth * (0.92 + 0.16 * fineInk) * NoirOutlineProximity(input.positionWS, _OutlineRefDist), 1e-5);
                float innerInk = (1.0 - smoothstep(0.0, max(inkWidth, 1e-5), facing)) * graze;
                color = lerp(color, _OutlineColor.rgb, innerInk * _InkStrength);

                // ---- Ink along the ALPHA silhouette, for flat leaf cards.
                // The inverted hull is OFF for these: on a flat card the hull is just a
                // shifted copy of the same plane, so it shows up as a floating rectangle
                // instead of an outline. The line is drawn here instead, straight off the
                // alpha edge of the cutout, which is exactly the drawn silhouette.
                #if defined(_ALPHATEST_ON)
                    // Band width comes from fwidth(uv) instead of _TexelSize: that keeps a constant
                    // pixel width on any resolution and does not rely on the compiler
                    // having generated a _TexelSize uniform for the texture.
                    float inkProximity = NoirOutlineProximity(input.positionWS, _OutlineRefDist);
                    float2 duv = fwidth(input.uv) * 1.5 * inkProximity;
                    float aL = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv - float2(duv.x, 0.0)).a;
                    float aR = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv + float2(duv.x, 0.0)).a;
                    float aD = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv - float2(0.0, duv.y)).a;
                    float aU = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv + float2(0.0, duv.y)).a;
                    float cutEdge = saturate(((1.0 - aL) + (1.0 - aR) + (1.0 - aD) + (1.0 - aU)) * _CutoutInk);
                    color = lerp(color, _OutlineColor.rgb, cutEdge);
                #endif

                // One sheet of paper over the whole frame.
                #if defined(_PAPER_ON)
                    float paperTex = SAMPLE_TEXTURE2D(_PaperTex, sampler_PaperTex, screenUV * _PaperTex_ST.xy + _PaperTex_ST.zw).r;
                    color = ApplyPaper(color, screenPx, _PaperScale, paperTex, _PaperStrength);
                #endif

                return half4(MixFog(color, input.fogFactor), baseSample.a);
            }
            ENDHLSL
        }

        // ------------------------------------------------------------------ shadows
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }

            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex ShadowVertex
            #pragma fragment ShadowFragment
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_instancing

            float3 _LightDirection;
            float3 _LightPosition;

            struct ShadowAttributes
            {
                float4 positionOS : POSITION;
                float3 normalOS  : NORMAL;
                float2 uv        : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct ShadowVaryings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            // URP sets _LightDirection / _LightPosition as globals before the shadow pass.
            float3 ApplyNoirShadowBias(float3 positionWS, float3 normalWS)
            {
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 lightDirectionWS = normalize(_LightPosition - positionWS);
                #else
                    float3 lightDirectionWS = _LightDirection;
                #endif
                return ApplyShadowBias(positionWS, normalWS, lightDirectionWS);
            }

            ShadowVaryings ShadowVertex(ShadowAttributes input)
            {
                ShadowVaryings output = (ShadowVaryings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);

                float4 positionCS = TransformWorldToHClip(ApplyNoirShadowBias(positionWS, normalWS));

                #if UNITY_REVERSED_Z
                    positionCS.z = min(positionCS.z, positionCS.w * UNITY_NEAR_CLIP_VALUE);
                #else
                    positionCS.z = max(positionCS.z, positionCS.w * UNITY_NEAR_CLIP_VALUE);
                #endif

                output.positionCS = positionCS;
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return output;
            }

            half4 ShadowFragment(ShadowVaryings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                #if defined(_ALPHATEST_ON)
                    clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).a - _Cutoff);
                #endif
                return 0;
            }
            ENDHLSL
        }

        // ------------------------------------------------------------------ depth prepass source
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

            ZWrite On
            ColorMask 0
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex DepthVertex
            #pragma fragment DepthFragment
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile_instancing

            struct DepthAttributes
            {
                float4 positionOS : POSITION;
                float2 uv        : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct DepthVaryings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            DepthVaryings DepthVertex(DepthAttributes input)
            {
                DepthVaryings output = (DepthVaryings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return output;
            }

            half4 DepthFragment(DepthVaryings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                #if defined(_ALPHATEST_ON)
                    clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).a - _Cutoff);
                #endif
                return 0;
            }
            ENDHLSL
        }
    }
}
