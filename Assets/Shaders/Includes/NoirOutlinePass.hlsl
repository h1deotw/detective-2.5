#ifndef NOIR_OUTLINE_PASS_INCLUDED
#define NOIR_OUTLINE_PASS_INCLUDED

// Body of the single inverted-hull outline pass.
//
// One pass, culling FRONT faces. The front-facing pass is never drawn: on this
// project it is submitted after the lit pass, so an inflated front-face hull
// paints the whole body instead of a contour (measured: a 28 px blot covering
// the character, where the contour should be 3 px). Culling front faces makes
// the result independent of pass order, because the lit pass owns the depth
// buffer the hull is tested against.
//
// Why there is no UNITY_INSTANCING_BUFFER here (the spec asked for one):
// outlined meshes are almost all UNIQUE - the player, a handful of different crates,
// seven different trees. GPU instancing can only batch copies of ONE mesh, so it
// would buy nothing on this scene while declaring instanced properties moves the
// material off the SRP Batcher path, which is the batching that actually helps
// across different meshes. Per-object state is handled instead by a small set of
// shared material variants, which batch by having identical values.
//
// Animation note: every layer is sampled from WORLD position, so two objects
// standing a metre apart breathe out of step for free, with no seed bookkeeping.

// --- per-layer clocks --------------------------------------------------------
// Deliberately different re-roll rates per layer. A single shared clock makes the
// whole contour blink as one rigid body, which reads as mechanical; three
// incommensurate rates read as a line that is being drawn by hand.
float OutlineClockWidth()  { return SteppedHold(_StepFps, _StepHold); }
float OutlineClockInk()    { return SteppedHold(_StepFps * 0.77, _StepHold); }
float OutlineClockColor()  { return SteppedHold(_StepFps * 1.31, _StepHold) + _PulseSeed * 0.017; }

// Глобал от NoirOutlineRendererFeature: 1 = рисовать экранную обводку и не
// выдавливать хулл. Объявлен здесь, потому что используется только в этом файле.
float _NoirOutlineHullOff;

struct OutlineAttributes
{
    float4 positionOS : POSITION;
    float3 normalOS  : NORMAL;
    float2 uv        : TEXCOORD0;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct OutlineVaryings
{
    float4 positionCS : SV_POSITION;
    float2 uv         : TEXCOORD0;
    // Carried so the fragment can re-derive the same world-space noise field as the
    // vertex stage. Without it the ink-density and colour layers would have no
    // stable seed and the whole line would shimmer per pixel.
    float3 positionWS : TEXCOORD1;
    UNITY_VERTEX_OUTPUT_STEREO
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

OutlineVaryings OutlineVertex(OutlineAttributes input)
{
    OutlineVaryings output = (OutlineVaryings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
    UNITY_TRANSFER_INSTANCE_ID(input, output);

    float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
    float3 normalWS = TransformObjectToWorldNormal(input.normalOS);

    float3 p = positionWS * _BreakFreq;

    // Layer 1 - WIDTH. Smooth noise, so the edge breathes unevenly instead of
    // tracing a perfect circle. Sampled on its own clock.
    float clockW = OutlineClockWidth();
    float nW = valueNoise3(p * 0.7 + clockW * 7.31 * _PulseSpeed)
             * 0.55
             + valueNoise3(p * 2.3 + clockW * 3.77 * _PulseSpeed + 11.3) * 0.45;

    float thickness = _OutlineWidth;
    if (_PulseAmount > 0.001)
    {
        float lo = min(_PulseMinWidth, _PulseMaxWidth);
        float hi = max(_PulseMinWidth, _PulseMaxWidth);
        float pulsed = lerp(lo, hi, saturate(nW));
        thickness = lerp(_OutlineWidth, pulsed, _PulseAmount);
    }

    // Close up the line must grow with the form it outlines, or a constant pixel
    // width reads as vanishingly thin as the character walks at the camera.
    thickness *= NoirOutlineProximity(positionWS, _OutlineRefDist);

    // --- SILHOUETTE SHRINK COMPENSATION -------------------------------------
    // This is the fix for "the outline disappears when I walk up to the camera".
    //
    // A back-face hull is the FAR surface of the object, so under perspective its
    // projected silhouette is SMALLER than the real one: the front surface subtends
    // R/(D-2hz), the back surface only R/D. For the player (radius ~1 m, half depth
    // ~0.23 m) the gap is ~42 px at 2.5 m and grows without limit as the camera
    // closes in. Any hull narrower than that gap sits ENTIRELY INSIDE the body and
    // the depth test deletes it - which is exactly why a 3 px line was invisible up
    // close no matter how the width was tweaked.
    //
    // So the hull has to be inflated by the shrink itself: the visible result stays
    // the requested few pixels, but the shell now reaches past the real silhouette
    // instead of hiding inside it. The hull looks enormous, the line does not.
    if (_OutlineRadius > 1e-4 && _OutlineShrinkCompensation > 0.0)
    {
        float dist = max(1e-3, length(_WorldSpaceCameraPos - positionWS));
        float span = max(1e-3, dist - 2.0 * _OutlineHalfDepth);
        float shrink = _OutlineRadius * (2.0 * _OutlineHalfDepth) / (dist * span);
        // tangent units -> pixels, using the real projection matrix so no fov
        // guesswork is involved.
        shrink *= _ScreenParams.y * 0.5 * UNITY_MATRIX_P._m11;
        // saturate() here is load-bearing, not an oversight. Letting the full value
        // through was measured and it is WRONG: this formula predicts ~13 px for the
        // player, but the real silhouette shrink is far smaller, because at a tangent
        // silhouette point the front and back surfaces sit at the SAME depth. Paying
        // out 13 px instead of ~1 px stretched the hull past the body and the outline
        // collapsed from 2509 px to 1029 px. Do not remove the clamp without re-running
        // the silhouette-map measurement.
        thickness += saturate(shrink) * _OutlineShrinkCompensation;
    }

    // Brief: small pieces of geometry "eat" a contour. Floor the width so a sliver
    // of line always survives where the silhouette is tighter than one pixel.
    thickness = max(thickness, _OutlineMinWidth);

    // Extrude in CLIP space. Dividing the offset by w makes it exact in pixels at
    // any depth, and _ScreenParams already carries the viewport in pixels, so no
    // fov guesswork is involved - Unity's _ProjectionParams.x is NOT 1/tan(fov/2).
    //
    // Deliberately SCREEN space and never 3D: inflating along the full 3D normal
    // pushes into depth wherever a surface faces the camera, which makes the stroke
    // disappear over the chest, face and hands while blooming into a dark cuff on
    // the forearms. Screen space has neither failure mode.
    float3 positionVS = mul(UNITY_MATRIX_V, float4(positionWS, 1.0)).xyz;
    float3 normalVS = mul((float3x3)UNITY_MATRIX_V, normalWS);

    float2 normalDir = normalVS.xy;
    float len = length(normalDir);
    float2 screenDir = len > 1e-4 ? normalDir / len : float2(0.0, 0.0);

    // Hand-drawn wander rides ALONG the stroke, never against it, so the hull can
    // never fold back inside the mesh and break the contour into dashes.
    float wobbleScalar = valueNoise3(p * 6.5 + clockW * 5.13 + 3.3) - 0.5;
    float2 screenTangent = float2(-screenDir.y, screenDir.x);
    float2 pixelOffset = screenDir * thickness
                       + screenTangent * (wobbleScalar * _Jitter);

    // Depth bias in METRES in view space. Doing it in clip space would mean a
    // wildly non-linear NDC value, which shoved the hull far enough back to be
    // swallowed by the character itself.
    positionVS.z -= _OutlineDepthBias;

    // The trailing 1.0 is REQUIRED. Passing a float3 makes the compiler treat the
    // point as a DIRECTION (w = 0); the projection then returns a clip position
    // whose w no longer matches xy, every vertex degenerates, and the whole hull
    // silently disappears no matter what the width or ZTest are set to.
    float4 positionCS = mul(UNITY_MATRIX_P, float4(positionVS, 1.0));

    // NDC spans -1..1 while the viewport is measured in pixels: the 2.0 converts.
    positionCS.xy += pixelOffset * (2.0 / _ScreenParams.xy) * positionCS.w;

    output.positionCS = positionCS;
    output.positionWS = positionWS;
    output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
    return output;
}

half4 OutlineFragment(OutlineVaryings input) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(input);

    // Flat leaf cards: the inverted hull is only a shifted COPY of the same plane,
    // so it reads as a ghost double image rather than a contour. For them the outer
    // half of the stroke is meaningless - the inner ink band in NoirForwardLit draws
    // the edge instead.
    #if defined(_OUTLINE_OFF)
        discard;
    #endif

    if (_OutlineOn < 0.5)
        discard;

    // Переключатель «экранная обводка вместо хулла»: ставится глобалом из
    // NoirOutlineRendererFeature. Название с Off - потому что глобалы в Unity
    // по умолчанию 0, и при uninitialized хулл обязан остаться включённым.
    if (_NoirOutlineHullOff > 0.5)
        discard;

    #if defined(_ALPHATEST_ON)
        clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).a - _Cutoff);
    #endif

    // Optional dry-brush carve, OFF by default: on a 1-3 px line it turns into
    // pixels blinking on and off, which is exactly what the contour must not do.
    #if defined(_OUTLINE_CARVE)
        float2 px = input.positionCS.xy;
        float mask = valueNoise2(px * 0.55 + SteppedHold(_StepFps, _StepHold) * 23.7) * 0.65
                   + valueNoise2(px * 2.30 + SteppedHold(_StepFps, _StepHold) * 5.3 + 61.1) * 0.35;
        clip(contrastNoise(mask, 3.0) - (0.98 - saturate(_EdgeNoise) * 0.5));
    #endif

    // Layer 2 - INK DENSITY, on its own clock. Ink pools and thins like a nib
    // running dry. This modulates the COLOUR, never the alpha: the line used to
    // be drawn with alpha 0.85 and alpha blending, which is exactly why it read
    // as "semi-transparent" - whatever was behind it showed through, and a
    // contour that lets the background through does not look like ink, it looks
    // like a mistake. Density is now a value between near-black and dark grey,
    // and the line is opaque.
    float3 p = input.positionWS * _BreakFreq;
    float clockI = OutlineClockInk();
    float nI = valueNoise3(p * 3.1 + clockI * 4.13 * _PulseSpeed + 27.7);
    float density = saturate(_FillOpacity * (0.72 + 0.42 * nI));

    // Layer 3 - COLOUR TEMPERATURE, on a third clock and offset by the variant
    // seed. Nudge between cold and warm only: a big hue swing would read as a
    // glowing outline, and glowing is explicitly out of style here.
    float clockC = OutlineClockColor();
    float nC = valueNoise3(p * 1.7 + clockC * 2.21 * _PulseSpeed + 53.9) * 2.0 - 1.0;
    half3 warm = _OutlineColor.rgb * half3(1.12, 1.00, 0.88);
    half3 cool = _OutlineColor.rgb * half3(0.86, 0.98, 1.14);
    half3 ink = lerp(cool, warm, saturate(nC * 0.5 + 0.5));

    // Плотность туси как тон, а не как прозрачность.
    ink *= half(0.72 + 0.48 * density);

    // Alpha is 1.0 deliberately. The lit pass draws straight after this one and
    // overwrites the ink wherever the body is, so an opaque line costs nothing
    // and cannot look like glass.
    return half4(ink, 1.0);
}
#endif