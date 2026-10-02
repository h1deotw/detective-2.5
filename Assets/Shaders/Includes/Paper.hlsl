#ifndef NOIR_PAPER_INCLUDED
#define NOIR_PAPER_INCLUDED

// Procedural paper: light fibres + grain over the whole frame.
// Also drawn in PIXELS - one sheet of paper for the entire frame, not one per object.
// That is what flattens the image: light from every object lands on the same sheet.

#include "Assets/Shaders/Includes/Noise.hlsl"

// Fibres: noise squeezed hard along X so it smears horizontally.
float PaperFibre(float2 px, float scale)
{
    float2 p = float2(px.x / (scale * 5.0), px.y / max(scale, 1.0));
    return fbm2(p, 3);
}

// Paper grain: fine noise on top of the fibres.
float PaperGrain(float2 px, float scale)
{
    return valueNoise2(px / max(scale * 0.4, 1.0));
}

// Brightness multiplier of the paper: 1 = clean sheet, lower = pencil pressure.
// texSample - external paper texture, pass 1.0 if none is assigned.
float PaperFactor(float2 px, float scale, float texSample)
{
    float f = PaperFibre(px, scale) * 0.6 + PaperGrain(px, scale) * 0.4;
    f = contrastNoise(f, 1.4);                     // soft noise -> crisp paper speckle
    float procedural = lerp(1.0, f, 0.5);          // never fully dirty
    return procedural * lerp(1.0, texSample, 0.5);
}

// Applies the paper sheet to an object color.
float3 ApplyPaper(float3 color, float2 px, float scale, float texSample, float strength)
{
    float factor = PaperFactor(px, scale, texSample);
    color *= lerp(1.0, factor, saturate(strength));
    // Anti-plastic tint shift: heavy pencil pressure drifts slightly cold.
    color.b *= lerp(1.0, 1.0 - 0.06 * (1.0 - factor), saturate(strength));
    return color;
}

#endif
