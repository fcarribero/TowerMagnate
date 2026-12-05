#ifndef TOWER_PEOPLE_COMMON_INCLUDED
#define TOWER_PEOPLE_COMMON_INCLUDED

// What every people shader shares, moved out of People.shader: the record and look layouts, where a
// person stands and which frame shows (PlacePerson), the five tinted layers (StackLayers) and the
// wedding guest or stress tint (PersonTint). People.shader draws the crowd with them,
// PortraitBlit.shader bakes the portraits with the layer code, and the person marks use the place.
// Include TowerCommon.hlsl first.

#include "InsideMotion.hlsl"
#include "PeopleFrames.hlsl"

// Matches PersonRecord in Core/Frames/PersonRecord.cs: 32 bytes.
struct PersonRecord
{
    float fromX;
    float fromY;
    float toX;
    float toY;
    uint id;
    uint look;
    uint bits;
    uint span;
};

// Matches PersonLookGpu in Core/Looks/PersonLookGpu.cs: 48 bytes.
struct PersonLook
{
    uint skin;
    uint hair;
    uint shirt;
    uint pants;
    float scaleX;
    float scaleY;
    uint pantsFrame;
    uint shirtFrame;
    uint skinFrame;
    uint hairFrame;
    uint fixedFrame;
    uint pad;
};

#define MODE_WALK 0u
#define MODE_WAIT 1u
#define MODE_STAIRS 2u
#define MODE_RIDE 3u
#define MODE_INSIDE 4u

#define BIT_FACING_LEFT 8u
#define BIT_GUEST 256u
#define BIT_ESCALATOR 2048u
#define BIT_LANDING 4096u
#define BIT_CAR_HOLD 8192u

// Depth by mode: walking, waiting and on stairs in front of the tower; inside rooms; in cars.
#define Z_CORRIDOR -0.4
#define Z_INSIDE 1.0
#define Z_RIDE 1.5

#define FRAME_WIDTH_PX 8.0
#define FRAME_HEIGHT_PX 16.0
// Columns a person takes inside a unit (INSIDE_PERSON_COLUMNS in peopleLayer.ts).
#define INSIDE_PERSON_COLUMNS 2.0

// GUEST_TINT #ffe9a8 (peopleLayer.ts), and STRESS_PINK #f07aa8 and STRESS_RED #d81e2a, the same as
// PersonWindowModel.StressPink and StressRed. sRGB.
static const float3 GuestTint = float3(255.0, 233.0, 168.0) / 255.0;
static const float3 StressPink = float3(240.0, 122.0, 168.0) / 255.0;
static const float3 StressRed = float3(216.0, 30.0, 42.0) / 255.0;
// How far a stressed person's color moves toward the stress color.
#define STRESS_MIX 0.35

// Where a person's frame is drawn this frame. positionOS and uv are the unit quad's corner. Returns
// false for a person drawn nowhere (inside, with no unit holding them). Otherwise gives the corner's
// world position, the art pixels from the frame's bottom-left corner (mirrored for a person facing
// left) and the frame offset from the stand frame.
bool PlacePerson(PersonRecord person, PersonLook look, float3 positionOS, float2 uv, float lerpT, float animMs,
    out float3 positionWS, out float2 artPixels, out uint frame)
{
    InsideName name = InsideNameOf(person.id);
    uint mode = person.bits & 7u;
    bool escalator = (person.bits & BIT_ESCALATOR) != 0u;
    bool facingLeft = (person.bits & BIT_FACING_LEFT) != 0u;
    float2 from = float2(person.fromX, person.fromY);
    float2 to = float2(person.toX, person.toY);
    float2 feet = lerp(from, to, lerpT);
    bool walking = mode == MODE_WALK || (mode == MODE_STAIRS && !escalator);
    bool idle = mode == MODE_WAIT || (mode == MODE_STAIRS && escalator);
    float z = Z_CORRIDOR;

    if ((person.bits & BIT_LANDING) != 0u)
    {
        // Off a flight: from the last pose to the flight's exit, then on along the floor.
        // The flight takes its share of the publish (bits 24-31, the steps left on it over
        // the gap, as landing() in interpolation.ts) and the walk the rest.
        float2 exitPoint = float2(asfloat(person.span), person.toY);
        float share = (float)(person.bits >> 24) / 255.0;
        if (lerpT < share)
        {
            feet = from + (exitPoint - from) * (lerpT / share);
            if (abs(exitPoint.x - from.x) > 1e-4) facingLeft = exitPoint.x < from.x;
            // An escalator carries its riders until they step off (walked <= 0 in peopleLayer.ts).
            if (escalator)
            {
                walking = false;
                idle = true;
            }
        }
        else
        {
            feet = exitPoint + (to - exitPoint) * saturate((lerpT - share) / max(1.0 - share, 1e-6));
            if (abs(to.x - exitPoint.x) > 1e-4) facingLeft = to.x < exitPoint.x;
        }
    }
    else if (mode == MODE_INSIDE)
    {
        uint width = (person.span >> 16) & 0xFFu;
        if (width == 0u)
        {
            // No unit holds the person: drawn nowhere, as the web skips them.
            positionWS = 0.0;
            artPixels = 0.0;
            frame = 0u;
            return false;
        }
        float3 inside = InsideLook(name, person.span & 0xFFFFu, width, animMs, INSIDE_PERSON_COLUMNS);
        // InsideLook gives the left edge; the feet are half a column right of it.
        feet.x = inside.x + 0.5;
        facingLeft = inside.y > 0.5;
        walking = inside.z > 0.5;
        idle = !walking;
        z = Z_INSIDE;
    }
    else if (mode == MODE_RIDE)
    {
        // On the car's lerp, waiting with it while its doors close.
        feet = lerp(from, to, CarBoxT((person.bits & BIT_CAR_HOLD) != 0u, lerpT));
        z = Z_RIDE;
    }

    // The drawn column is the left edge, half a column left of the feet.
    frame = PersonFrame(walking, idle, feet.x - 0.5, animMs, name);

    // The stretched frame covers whole art pixels: its left edge is rounded to one, as PersonRig.place does.
    float widthPx = FRAME_WIDTH_PX * look.scaleX;
    float heightPx = FRAME_HEIGHT_PX * look.scaleY;
    float leftPx = floor(feet.x / TOWER_ART_PIXEL - widthPx * 0.5 + 0.5);
    positionWS = float3(
        (leftPx + positionOS.x * widthPx) * TOWER_ART_PIXEL,
        feet.y + positionOS.y * heightPx * TOWER_ART_PIXEL,
        z);
    float u = facingLeft ? 1.0 - uv.x : uv.x;
    artPixels = float2(u * FRAME_WIDTH_PX, uv.y * FRAME_HEIGHT_PX);
    return true;
}

float3 UnpackRgb(uint packed)
{
    return SRGBToLinear(float3((packed >> 16) & 0xFFu, (packed >> 8) & 0xFFu, packed & 0xFFu) / 255.0);
}

// Puts one sampled layer, tinted, over what is stacked so far.
void StackTexel(inout float4 color, float4 layer, float3 tint)
{
    layer.rgb *= tint;
    color.rgb = lerp(color.rgb, layer.rgb, layer.a);
    color.a = layer.a + color.a * (1.0 - layer.a);
}

// Puts one layer over what is stacked so far. The point stays inside the frame: SpriteUv
// repeats a sprite, and at the frame's top or right edge it would read the opposite edge.
void Stack(inout float4 color, uint sprite, float3 tint, float2 artPixels)
{
    float2 inside = clamp(artPixels, 0.001, float2(FRAME_WIDTH_PX, FRAME_HEIGHT_PX) - 0.001);
    float4 layer = SAMPLE_TEXTURE2D(_Atlas, sampler_Atlas, SpriteUv(sprite, inside));
    StackTexel(color, layer, tint);
}

// The five layers of a frame (pants, shirt, skin, hair, fixed), the first four tinted with the look's colors.
float4 StackLayers(PersonLook look, uint frame, float2 artPixels)
{
    float4 color = 0.0;
    Stack(color, look.pantsFrame + frame, UnpackRgb(look.pants), artPixels);
    Stack(color, look.shirtFrame + frame, UnpackRgb(look.shirt), artPixels);
    Stack(color, look.skinFrame + frame, UnpackRgb(look.skin), artPixels);
    Stack(color, look.hairFrame + frame, UnpackRgb(look.hair), artPixels);
    Stack(color, look.fixedFrame + frame, 1.0, artPixels);
    return color;
}

// The wedding guest tint, or the stress tint of a stressed person (record bits 4-5), on a linear color.
float3 PersonTint(float3 color, uint bits)
{
    uint stress = (bits >> 4) & 3u;
    if ((bits & BIT_GUEST) != 0u)
    {
        color *= SRGBToLinear(GuestTint);
    }
    else if (stress > 0u)
    {
        // Mixed in sRGB: a linear mix would lift dark hair, trousers and outlines toward the stress color.
        float3 stressColor = stress == 1u ? StressPink : StressRed;
        color = SRGBToLinear(lerp(LinearToSRGB(color), stressColor, STRESS_MIX));
    }
    return color;
}

#endif
