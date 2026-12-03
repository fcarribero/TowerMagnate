#ifndef TOWER_PEOPLE_FRAMES_INCLUDED
#define TOWER_PEOPLE_FRAMES_INCLUDED

#include "InsideMotion.hlsl"

// Port of Core/Plans/PersonFrames.cs, checked against it by PersonFramesShaderTests: which frame of
// a person's sprite to draw, as an offset from the stand frame (AtlasCatalog's people frame order).

#define PERSON_FRAME_STAND 0u
#define PERSON_FRAME_WALK 1u
#define PERSON_FRAME_IDLE 3u
// IDLE_FRAME_MS in peopleLayer.ts.
#define PERSON_IDLE_FRAME_MS 500.0

// idlePhase of peopleLayer.ts over "p" + id: a small number, so people who stand together do not breathe in step.
uint PersonIdlePhase(InsideName name)
{
    uint hash = 112u;
    for (uint index = name.first; index < INSIDE_NAME_DIGITS; index++)
    {
        hash = (hash * 31u + name.chars[index]) % 1009u;
    }
    return hash;
}

// A walker shows walk_01 or walk_02 by the drawn column (its left edge), as floorSprite does with
// floor(column * 2) % 2, so the legs move with the distance walked and walkers are out of step.
// Someone standing still alternates the idle frames on the animation clock from their own phase.
uint PersonFrame(bool walking, bool idle, float column, float animMs, InsideName name)
{
    if (walking) return PERSON_FRAME_WALK + (uint)floor(max(column, 0.0) * 2.0) % 2u;
    if (idle) return PERSON_FRAME_IDLE + ((uint)floor(animMs / PERSON_IDLE_FRAME_MS) + PersonIdlePhase(name)) % 2u;
    return PERSON_FRAME_STAND;
}

#endif
