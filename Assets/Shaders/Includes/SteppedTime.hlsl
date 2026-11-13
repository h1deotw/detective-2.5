#ifndef NOIR_STEPPED_TIME_INCLUDED
#define NOIR_STEPPED_TIME_INCLUDED

// Stepped time - low-frequency animation (Spider-Verse / Silver Pines style).
// The game renders at 60 fps, but every "boiling" element (ink contour, wind, grain,
// breathing frame) reads time from a quantized clock instead of _Time, so it holds
// still inside one step and jumps once every 1/fps seconds. Result: no shimmer,
// a deliberate 8-15 fps "boil" on top of smooth 60 fps rendering.
//
// _NoirStepFpsOverride is a GLOBAL (set from C# by SteppedTimeProvider):
//   0  = off, every effect keeps its own fps (wind 13, grain 12, outline 15, breath 6...)
//   >0 = force this fps for the whole picture, so the debug hotkeys resync everything.
float _NoirStepFpsOverride;

float NoirResolveStepFps(float fps)
{
    return _NoirStepFpsOverride > 0.5f ? _NoirStepFpsOverride : fps;
}

float SteppedTime(float fps)
{
    fps = max(NoirResolveStepFps(fps), 0.0001f);
    return floor(_Time.y * fps + 0.0001f) / fps;
}

// Integer step index - feed it to the hashes so every step gets its own jitter phase.
float SteppedIndex(float fps)
{
    fps = max(NoirResolveStepFps(fps), 0.0001f);
    return floor(_Time.y * fps + 0.0001f);
}

// UV offset that stays fixed inside a step - grain and sketch must not crawl per frame.
float2 SteppedShift(float fps)
{
    float stepIndex = SteppedIndex(fps);
    return float2(stepIndex, stepIndex * 1.6180339887f);
}

// Holds a value for N steps, then jumps - for out-of-sync pulsing
// (Se7en light flicker, rare contour gaps).
float SteppedHold(float fps, float holdSteps)
{
    float stepIndex = SteppedIndex(fps);
    return floor(stepIndex / max(holdSteps, 1.0)) * max(holdSteps, 1.0);
}

#endif
