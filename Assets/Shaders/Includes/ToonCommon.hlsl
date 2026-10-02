#ifndef NOIR_TOON_COMMON_INCLUDED
#define NOIR_TOON_COMMON_INCLUDED

// Shared toon stepping for every noir surface (characters, props, ground, water).
// Three hard steps, no gradients - the whole look depends on the steps being hard.
//
//   ndotl <  deepCut        -> 0        deep shadow, solid fill, no screentone
//   deepCut..lightCut       -> midLevel middle tone, the ONLY place screentone lives
//   ndotl >= lightCut       -> 1.0      highlight, clean, no screentone
//
// The three bands are the point: with only two, screentone had nowhere to go but
// onto the lit surface, and hatch lines on a bright tone read as dirt, not as tone.
//
// midLevel is the value of the MIDDLE step and is a palette choice, not a technical
// one: at 0.4 the middle step mixes mostly the shadow colour and reads as dirty dark
// grey instead of a clean mid tone. 0.6 keeps the three steps clearly distinct.
float ToonRamp(float ndotl, float lightCut, float deepCut, float midLevel)
{
    // 0 only inside the deepest band; above deepCut the value is midLevel or 1.
    float aboveDeep = step(deepCut, ndotl);
    float isLight = step(lightCut, ndotl);
    return aboveDeep * lerp(midLevel, 1.0, isLight);
}

// Final light level 0..1 for the noir pipeline: toon steps x shadow attenuation.
// Cast shadows fall into the deepest step on purpose - noir shadows are hard.
//
// The shadow attenuation is QUANTIZED to 0/1 on purpose as well. A soft penumbra
// multiplied into a hard toon step gives a continuous gradient, and the screentone
// ramp then turns that gradient into black stripes across every cast shadow.
// Hard in, hard out: the steps stay steps.
float NoirLightLevel(float ndotl, float lightCut, float deepCut, float shadowAttenuation, float midLevel)
{
    float toon = ToonRamp(ndotl, lightCut, deepCut, midLevel);
    float shadowStep = step(0.5, saturate(shadowAttenuation));
    return toon * shadowStep;
}

// How much FATTER the ink line gets because the surface is CLOSER to the camera.
//
// A constant pixel width is the trap here: when the character walks up to the camera
// its body grows on screen but the line stays the same size, so the line reads as
// thinner and thinner until it is barely there. A hand-inked line grows with the form
// it outlines, so the width is scaled by distance: nominal at referenceDistance,
// up to 1.55x when very close, down to 0.85x far away so the scene never turns into a mesh.
//
// The 0.85 floor is what makes the line THINNEST in the distance and THICKEST up
// close, which is the point. It is safe now that the vertex wobble rides along
// the stroke instead of fighting the outward direction: an earlier version mixed
// a free 2D jitter into the normal offset, so a thinned-out stroke was cancelled
// from the inside and read as MISSING rather than thin.
//
// The floor was 0.7 and that was the "the outline disappears" bug: two thirds of
// the nominal width plus a minimum-width clamp left a ~1 px hairline at playing
// distance, and a hairline dark line against a dark toon tone is invisible - it
// reads as missing on the shadow side and present on the lit side, which is
// exactly the "only visible from certain angles" report. A contour has to stay
// clearly wider than one pixel everywhere, so the floor is now 0.85.
float NoirOutlineProximity(float3 positionWS, float referenceDistance)
{
    float viewDepth = max(distance(_WorldSpaceCameraPos.xyz, positionWS), 0.05);
    return clamp(referenceDistance / viewDepth, 0.85, 1.55);
}

#endif
