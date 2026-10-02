#ifndef NOIR_SCREENTONE_INCLUDED
#define NOIR_SCREENTONE_INCLUDED

// Screen-space screentone (manga hatching / halftone), fully procedural - no textures.
//  - Hatching and halftone dots are generated in PIXELS, not in UV space, so the pattern
//    does not swim over the surface and does not crawl when the camera moves.
//  - Density grows with shadow: clean in light, dense in shadow (brief rule 1.3).
//  - Anti-aliased with fwidth() - the Posterize pass can quantize the mask freely
//    afterwards without turning the lines into shimmering moire.

#include "Assets/Shaders/Includes/Noise.hlsl"

// Diagonal hatching.
// px      - pixel coordinates
// angleRad- hatch direction
// spacing - distance between lines, px
// ink     - 0..1 line thickness (0 = clean, 1 = solid fill)
float ToneHatch(float2 px, float angleRad, float spacing, float ink)
{
    float2 dir = float2(cos(angleRad), sin(angleRad));
    float s = dot(px, float2(-dir.y, dir.x)) / max(spacing, 0.5);
    float f = abs(frac(s) - 0.5) * 2.0;            // 0 on the line, 1 in the gap
    float w = max(fwidth(s) * 2.0, 0.002);         // derivative-based AA
    float halfWidth = saturate(ink) * 0.5;
    return 1.0 - smoothstep(halfWidth - w, halfWidth + w, f);
}

// Halftone dot grid. Dots grow with ink.
float ToneHalftone(float2 px, float angleRad, float spacing, float ink)
{
    float2 dir = float2(cos(angleRad), sin(angleRad));
    float2 q = float2(dot(px, dir), dot(px, float2(-dir.y, dir.x))) / max(spacing, 0.5);
    float2 g = frac(q) - 0.5;
    float d = length(g) * 2.0;                     // 0 in dot center, 1 in cell corner
    float w = max(fwidth(d), 0.002);
    float r = saturate(ink);
    return 1.0 - smoothstep(r - w, r + w, d);
}

// mode: 0 = hatch, 1 = hatch + dots, 2 = dots only.
// The third branch exists because lerp(hatch, max(hatch, dots), mode) can never drop
// the hatch: max() keeps it at any weight, so "dots" always meant "dots on top of
// diagonal lines". That is why switching the mid tone to a halftone still left
// stripes - the hatch was being drawn no matter what the mode said.
float Screentone(float2 px, float mode, float angleRad, float spacing, float ink)
{
    float hatch = ToneHatch(px, angleRad, spacing, ink);
    float dots = ToneHalftone(px, angleRad, spacing, ink);
    float both = lerp(hatch, max(hatch, dots), saturate(mode));
    return lerp(both, dots, saturate(mode - 1.0));
}

// How much tone is needed at a given light level (0 = deep shadow, 1 = lit).
// Tone fades in below 'start' and is full below 'end'.
// Edges are sorted on purpose: callers may pass them in any order, and a plain
// smoothstep(start > end) inverts the ramp and paints tone on the LIT surfaces.
float ScreentoneStrength(float light, float start, float end)
{
    float lo = min(start, end);
    float hi = max(start, end);
    return 1.0 - smoothstep(lo, hi, light);
}

// Line thickness / dot radius from tone strength, normalised by inkMax
// so the slider cannot swallow the base color completely.
float ScreentoneInk(float strength, float inkMax)
{
    return saturate(strength * max(inkMax, 0.0));
}

// Tone threshold: removes weak noise at the shadow edge (anti-moire).
float ScreentoneCut(float tone, float cut)
{
    return smoothstep(cut * 0.6, max(cut, 0.001), tone);
}

#endif
