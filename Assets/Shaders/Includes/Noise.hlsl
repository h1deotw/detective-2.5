#ifndef NOIR_NOISE_INCLUDED
#define NOIR_NOISE_INCLUDED

// Shared noise for the whole noir look: contour, paper, screentone, wind, grain.
// Sine-free hashes (Dave Hoskins) - cheaper than hash(sin(dot(...))) and free of the
// axis-aligned banding that shows up badly on 90-degree edges such as ink contours.

// ---------------------------------------------------------------- hashes

float hash11(float p)
{
    p = frac(p * 0.1031f);
    p *= p + 33.33f;
    p *= p + p;
    return frac(p);
}

float hash21(float2 p)
{
    float3 p3 = frac(float3(p.xyx) * 0.1031f);
    p3 += dot(p3, p3.yzx + 33.33f);
    return frac((p3.x + p3.y) * p3.z);
}

float hash13(float3 p3)
{
    p3 = frac(p3 * 0.1031f);
    p3 += dot(p3, p3.zyx + 31.32f);
    return frac((p3.x + p3.y) * p3.z);
}

float hash31(float3 p3)
{
    p3 = frac(p3 * 0.1031f);
    p3 += dot(p3, p3.zyx + 31.32f);
    return frac((p3.z + p3.x) * p3.y);
}

float hash33(float3 p3)
{
    p3 = frac(p3 * float3(0.1031f, 0.1030f, 0.0973f));
    p3 += dot(p3, p3.yxz + 33.33f);
    return frac((p3.xxy + p3.yxx) * p3.zyx);
}

// ---------------------------------------------------------------- value noise

float valueNoise2(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    float2 u = f * f * (3.0 - 2.0 * f);

    float a = hash21(i + float2(0.0, 0.0));
    float b = hash21(i + float2(1.0, 0.0));
    float c = hash21(i + float2(0.0, 1.0));
    float d = hash21(i + float2(1.0, 1.0));

    return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
}

float valueNoise3(float3 p)
{
    float3 i = floor(p);
    float3 f = frac(p);
    float3 u = f * f * (3.0 - 2.0 * f);

    float n000 = hash13(i + float3(0.0, 0.0, 0.0));
    float n100 = hash13(i + float3(1.0, 0.0, 0.0));
    float n010 = hash13(i + float3(0.0, 1.0, 0.0));
    float n110 = hash13(i + float3(1.0, 1.0, 0.0));
    float n001 = hash13(i + float3(0.0, 0.0, 1.0));
    float n101 = hash13(i + float3(1.0, 0.0, 1.0));
    float n011 = hash13(i + float3(0.0, 1.0, 1.0));
    float n111 = hash13(i + float3(1.0, 1.0, 1.0));

    float x00 = lerp(n000, n100, u.x);
    float x10 = lerp(n010, n110, u.x);
    float x01 = lerp(n001, n101, u.x);
    float x11 = lerp(n011, n111, u.x);

    return lerp(lerp(x00, x10, u.y), lerp(x01, x11, u.y), u.z);
}

// ---------------------------------------------------------------- fbm

// Fractal noise, roughly [0,1]. 3-4 octaves is enough for hatching and paper.
float fbm2(float2 p, int octaves)
{
    float sum = 0.0;
    float amp = 0.5;
    float norm = 0.0;

    [unroll(4)]
    for (int i = 0; i < octaves; i++)
    {
        sum += valueNoise2(p) * amp;
        norm += amp;
        p *= 2.03;
        amp *= 0.5;
    }

    return norm > 0.0 ? sum / norm : 0.0;
}

float fbm3(float3 p, int octaves)
{
    float sum = 0.0;
    float amp = 0.5;
    float norm = 0.0;

    [unroll(4)]
    for (int i = 0; i < octaves; i++)
    {
        sum += valueNoise3(p) * amp;
        norm += amp;
        p *= 2.03;
        amp *= 0.5;
    }

    return norm > 0.0 ? sum / norm : 0.0;
}

// ---------------------------------------------------------------- utils

// Contrast remap of noise: turns soft fbm into crisp patches / strokes.
float contrastNoise(float n, float contrast)
{
    n = saturate(n);
    return saturate((n - 0.5) * contrast + 0.5);
}

// Linear remap of [0,1] into [lo,hi]
float remap01(float n, float lo, float hi)
{
    return lo + saturate(n) * (hi - lo);
}

#endif
