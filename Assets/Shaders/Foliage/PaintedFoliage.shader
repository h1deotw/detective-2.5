Shader "Noir/Foliage/PaintedFoliage"
{
    // Phase 2 - painted foliage. Reuses the whole noir toon pipeline but drops the
    // inverted-hull outline (a flat leaf card would just become a shifted copy of
    // itself) and adds the four things that make a tree read as a painted drawing:
    //   - wind sway (vertex, stepped clock) so the canopy moves as one rhythm;
    //   - world-space fbm variation so the green is not one flat PSX colour;
    //   - a cold dim rim that separates leaves from the sky;
    //   - a coarser, sparser screentone for the leaves.
    // The silhouette is inked off the alpha edge, exactly like the cutout cards in
    // NoirToon (_CutoutInk), which is why there is no hull pass here at all.
    Properties
    {
        [MainTexture] _BaseMap("Base Map", 2D) = "white" {}
        [MainColor] _BaseColor("Base Color", Color) = (0.32, 0.37, 0.35, 1)

        [Header(Noir Palette)]
        _LightColor("Light Tint (cool)", Color) = (0.78, 0.82, 0.88, 1)
        _ShadowColor("Shadow (deep blue-black)", Color) = (0.078, 0.102, 0.118, 1)
        _RampMid("Mid -> Light Cut", Range(0, 1)) = 0.8
        _RampDeep("Deep -> Mid Cut", Range(0, 1)) = 0.22
        _MidLevel("Mid Step Value", Range(0.2, 0.9)) = 0.6

        [Header(Painted Variation)]
        // fbm in world space that shifts brightness and a little hue. This is what
        // kills the "one flat green" look of an untextured PSX foliage pack.
        _VariaStrength("Variation Strength", Range(0, 1)) = 0.7
        _VariaScale("Variation Scale", Range(0.05, 4)) = 0.35
        _VariaWarm("Variation Warm Color", Color) = (0.46, 0.50, 0.38, 1)
        _VariaCool("Variation Cool Color", Color) = (0.24, 0.30, 0.34, 1)

        [Header(Rim)]
        // Cold dim edge light by default: the brief's "cold, dim" rim, not a glow.
        _RimColor("Rim Color", Color) = (0.62, 0.72, 0.82, 1)
        _RimStrength("Rim Strength", Range(0, 2)) = 0.5
        _RimExp("Rim Exponent", Range(0.5, 8)) = 3

        [Header(Screentone Leaves)]
        [Toggle(_SCREENTONE_ON)] _ScreentoneOn("Screentone", Float) = 1
        // Leaves use a COARSER, sparser screen than props: the dot step is larger
        // and the ink weaker, so a canopy does not turn into a grey mess.
        _ToneScaleLeaf("Dot Step (px)", Range(2, 40)) = 14
        _ToneCut("Dot Threshold", Range(0, 1)) = 0.15
        _ToneStrengthLeaf("Screentone Strength", Range(0, 1)) = 0.4
        _ToneInkMax("Max Ink", Range(0, 1)) = 0.4
        _ToneDepth("Tone Depth", Range(0, 1)) = 0.5
        _ToneAngle("Screen Angle", Range(0, 180)) = 45
        _ToneMode("Tone Mode (0 hatch / 1 both / 2 dots)", Range(0, 2)) = 2

        [Header(Paper)]
        [Toggle(_PAPER_ON)] _PaperOn("Paper", Float) = 1
        _PaperScale("Paper Grain Scale", Range(20, 600)) = 220
        _PaperStrength("Paper Strength", Range(0, 1)) = 0.25
        _PaperTex("Paper Texture (optional)", 2D) = "white" {}

        [Header(Wind)]
        [Toggle(_WIND_ON)] _WindOn("Wind", Float) = 1
        _WindStrength("Wind Strength (m)", Range(0, 1)) = 0.12
        _WindSpeed("Wind Speed", Range(0, 3)) = 0.7
        // Height at which the sway reaches full amplitude (object space). Above it the
        // displacement is clamped, so a tall trunk does not fold over.
        _WindHeight("Wind Full Height (m)", Range(0.1, 20)) = 3
        // Occasional strong gust layered on the base sway.
        _GustStrength("Gust Strength", Range(0, 1)) = 0.35
        _WindStepFps("Wind Step FPS", Range(4, 30)) = 13
        _WindPhase("Wind Phase", Range(0, 100)) = 0

        [Header(Ink Outline Alpha Edge)]
        _OutlineColor("Outline Color", Color) = (0.04, 0.05, 0.06, 1)
        // Distance in meters at which the ink has its nominal pixel width.
        _OutlineRefDist("Outline Reference Distance (m)", Range(0.5, 30)) = 6
        _InkStrength("Ink Strength (inner edge)", Range(0, 1)) = 0.85
        _OutlineWidth("Outline Width (px)", Range(0, 6)) = 2.2
        // Ink along the alpha silhouette. Flat cards cannot use a hull, so the contour
        // is drawn straight off the cutout edge.
        _CutoutInk("Ink Along Cutout Edge", Range(0, 1)) = 0.55

        [Header(Rendering)]
        _Cull("Cull", Float) = 0
        [Toggle(_ALPHATEST_ON)] _AlphaClip("Alpha Clipping", Float) = 1
        _Cutoff("Alpha Cutoff", Range(0, 1)) = 0.5
        [Toggle(_VERTEXCOLOR_ON)] _VertexColor("Vertex Color", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "UniversalMaterialType" = "Lit"
            "Queue" = "Geometry"
        }

        LOD 300

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "Assets/Shaders/Includes/Noise.hlsl"
        #include "Assets/Shaders/Includes/SteppedTime.hlsl"
        #include "Assets/Shaders/Includes/Screentone.hlsl"
        #include "Assets/Shaders/Includes/Paper.hlsl"
        #include "Assets/Shaders/Includes/ToonCommon.hlsl"

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);
        TEXTURE2D(_PaperTex);
        SAMPLER(sampler_PaperTex);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half4 _LightColor;
            half4 _ShadowColor;
            half _RampMid;
            half _RampDeep;
            half _MidLevel;
            half _VariaStrength;
            float _VariaScale;
            half4 _VariaWarm;
            half4 _VariaCool;
            half4 _RimColor;
            half _RimStrength;
            half _RimExp;
            half _ScreentoneOn;
            half _ToneScaleLeaf;
            half _ToneCut;
            half _ToneStrengthLeaf;
            half _ToneInkMax;
            half _ToneDepth;
            half _ToneAngle;
            half _ToneMode;
            half _PaperOn;
            half _PaperScale;
            half _PaperStrength;
            float4 _PaperTex_ST;
            half _WindOn;
            half _WindStrength;
            half _WindSpeed;
            half _WindHeight;
            half _GustStrength;
            half _WindStepFps;
            half _WindPhase;
            half4 _OutlineColor;
            float _OutlineRefDist;
            half _InkStrength;
            float _OutlineWidth;
            float _CutoutInk;
            half _Cull;
            half _Cutoff;
        CBUFFER_END

        // Shared wind displacement. Returns the object-space offset added to the
        // vertex. Amplitude grows with height above the pivot so the trunk barely
        // moves and the canopy swings - the way a painted tree is animated in 2D.
        float3 FoliageWindOffset(float3 positionOS, float3 positionWS, float phase)
        {
            if (_WindOn < 0.5)
            {
                return float3(0, 0, 0);
            }

            float h = saturate(positionOS.y / max(_WindHeight, 0.001));
            h = h * h;

            float clock = SteppedTime(_WindStepFps);
            // Base sway: two slow waves on different axes so the canopy describes a
            // lazy figure-eight rather than sliding along one line.
            float t = clock * _WindSpeed + phase * 0.137;
            float wx = sin(t * 6.2831853) * 0.6 + sin(t * 1.7 + 1.3) * 0.4;
            float wz = cos(t * 5.1 + 0.6) * 0.5;

            // Gust: a rare, stronger push gated by stepped noise so it reads as a
            // single event, not a continuous wobble.
            float gustGate = valueNoise2(float2(floor(t * 0.5), phase * 3.1)) ;
            float gust = smoothstep(0.72, 1.0, gustGate) * _GustStrength;

            float2 dir = float2(wx, wz) * (1.0 + gust);
            return float3(dir.x, 0.0, dir.y) * (_WindStrength * h);
        }

        ENDHLSL

        // ------------------------------------------------------------------ main lit pass
        Pass
        {
            Name "FoliageForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            Cull [_Cull]
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma vertex FoliageVertex
            #pragma fragment FoliageFragment
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma shader_feature_local _SCREENTONE_ON
            #pragma shader_feature_local _PAPER_ON
            #pragma shader_feature_local _VERTEXCOLOR_ON
            #pragma shader_feature_local _WIND_ON
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _SHADOWS_SOFT
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                #if defined(_VERTEXCOLOR_ON)
                    float4 color : COLOR;
                #endif
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                #if defined(_VERTEXCOLOR_ON)
                    float4 color : TEXCOORD3;
                #endif
                UNITY_VERTEX_OUTPUT_STEREO
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings FoliageVertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);

                // World-space phase keeps every tree desynced from its neighbour.
                float phase = positionWS.x * 0.13 + positionWS.z * 0.17 + _WindPhase;
                float3 offsetOS = FoliageWindOffset(input.positionOS.xyz, positionWS, phase);
                positionWS += offsetOS;

                output.positionCS = TransformWorldToHClip(positionWS);
                output.positionWS = positionWS;
                output.normalWS = normalWS;
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);

                #if defined(_VERTEXCOLOR_ON)
                    output.color = input.color;
                #endif
                return output;
            }

            half4 FoliageFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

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

                float3 viewDirWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                float3 normalWS = normalize(input.normalWS);

                // Two-sided leaf cards: flip the normal to the camera side so both
                // faces of a card catch the same light.
                if (dot(normalWS, viewDirWS) < 0.0) normalWS = -normalWS;

                // ---- Painted variation: fbm in world space shifts the albedo between
                // a warm and a cool tint. Sampled on the vertex world position so the
                // patches stay locked to the tree as it sways.
                float varia = fbm3(input.positionWS * _VariaScale, 3);
                half3 variaTint = lerp(_VariaCool.rgb, _VariaWarm.rgb, varia);
                albedo = lerp(albedo, albedo * variaTint * 2.0, _VariaStrength);

                #if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE) || defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                    Light mainLight = GetMainLight(shadowCoord);
                #else
                    Light mainLight = GetMainLight();
                #endif

                float ndotl = saturate(dot(normalWS, mainLight.direction));
                half light = NoirLightLevel(ndotl, _RampMid, _RampDeep, mainLight.shadowAttenuation, _MidLevel);

                half3 color = albedo * lerp(_ShadowColor.rgb, _LightColor.rgb, light);

                // ---- Rim: cold dim edge. Uses N.V so it traces the leaf silhouette.
                float rim = pow(saturate(1.0 - abs(dot(normalWS, viewDirWS))), _RimExp);
                color += _RimColor.rgb * rim * _RimStrength;

                // ---- Coarse leaf screentone, middle step only (same logic as NoirToon,
                // but a bigger dot and weaker ink so a canopy does not grey out).
                #if defined(_SCREENTONE_ON)
                    float inMidStep = step(0.001, light) * (1.0 - step(_MidLevel + 0.001, light));
                    float toneStrength = _ToneStrengthLeaf * inMidStep;
                    float ink = ScreentoneInk(toneStrength, _ToneInkMax);
                    float tone = Screentone(screenPx, _ToneMode, radians(_ToneAngle), _ToneScaleLeaf, ink);
                    tone = ScreentoneCut(tone, _ToneCut) * inMidStep;
                    half3 toneTarget = lerp(_ShadowColor.rgb, color, 1.0 - _ToneDepth);
                    color = lerp(color, toneTarget, tone);
                #endif

                // ---- Inner ink contour (fwidth(N.V) band), same technique as NoirToon.
                float facing = saturate(abs(dot(normalWS, viewDirWS)));
                float graze = 1.0 - smoothstep(0.10, 0.30, facing);
                float inkNoise = valueNoise2(screenPx * 0.09);
                float fineInk = valueNoise2(screenPx * 0.31) * 0.45 + inkNoise * 0.55;
                float inkWidth = max(fwidth(facing) * _OutlineWidth * (0.92 + 0.16 * fineInk) * NoirOutlineProximity(input.positionWS, _OutlineRefDist), 1e-5);
                float innerInk = (1.0 - smoothstep(0.0, max(inkWidth, 1e-5), facing)) * graze;
                color = lerp(color, _OutlineColor.rgb, innerInk * _InkStrength);

                // ---- Ink along the ALPHA silhouette - the only outline a flat card can
                // have. No hull pass exists in this shader on purpose.
                #if defined(_ALPHATEST_ON)
                    float inkProximity = NoirOutlineProximity(input.positionWS, _OutlineRefDist);
                    float2 duv = fwidth(input.uv) * 1.5 * inkProximity;
                    float aL = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv - float2(duv.x, 0.0)).a;
                    float aR = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv + float2(duv.x, 0.0)).a;
                    float aD = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv - float2(0.0, duv.y)).a;
                    float aU = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv + float2(0.0, duv.y)).a;
                    float cutEdge = saturate(((1.0 - aL) + (1.0 - aR) + (1.0 - aD) + (1.0 - aU)) * _CutoutInk);
                    color = lerp(color, _OutlineColor.rgb, cutEdge);
                #endif

                #if defined(_PAPER_ON)
                    float paperTex = SAMPLE_TEXTURE2D(_PaperTex, sampler_PaperTex, screenUV * _PaperTex_ST.xy + _PaperTex_ST.zw).r;
                    color = ApplyPaper(color, screenPx, _PaperScale, paperTex, _PaperStrength);
                #endif

                return half4(color, baseSample.a);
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
            #pragma shader_feature_local _WIND_ON
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_instancing

            float3 _LightDirection;
            float3 _LightPosition;

            struct ShadowAttributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct ShadowVaryings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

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

                // Shadow follows the sway so the canopy shadow moves with the mesh.
                float phase = positionWS.x * 0.13 + positionWS.z * 0.17 + _WindPhase;
                positionWS += FoliageWindOffset(input.positionOS.xyz, positionWS, phase);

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
                float2 uv         : TEXCOORD0;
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
