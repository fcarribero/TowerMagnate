// Every drawn person in one instanced draw. Each instance is a PersonRecord: the vertex shader lerps
// it from its from to its to position by _LerpT, moves people inside units with InsideLook on
// _AnimMs, picks the depth from the mode and the frame from the mode and the clock, and stretches the
// 8 by 16 frame by the look's scale with the feet as the anchor. The fragment shader stacks the five
// layers of the frame (pants, shirt, skin, hair, fixed), tints the first four with the look's
// colors, applies the wedding guest or the stress tint, and alpha-clips.
Shader "TowerMagnate/People"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" }

        Pass
        {
            Name "People"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag

            #include "TowerCommon.hlsl"
            #include "InsideMotion.hlsl"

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

            StructuredBuffer<PersonRecord> _People;
            StructuredBuffer<PersonLook> _Looks;
            // 0 at a frame's FromStep, 1 at its Step (RenderClock.T).
            float _LerpT;
            // AnimationClock.WrappedMs.
            float _AnimMs;

            #define MODE_WALK 0u
            #define MODE_WAIT 1u
            #define MODE_STAIRS 2u
            #define MODE_RIDE 3u
            #define MODE_INSIDE 4u

            #define BIT_FACING_LEFT 8u
            #define BIT_GUEST 256u
            #define BIT_ESCALATOR 2048u
            #define BIT_LANDING 4096u

            // Depth by mode: walking, waiting and on stairs in front of the tower; inside rooms; in cars.
            #define Z_CORRIDOR -0.4
            #define Z_INSIDE 1.0
            #define Z_RIDE 1.5

            // Frame offsets from a subject's stand frame (AtlasCatalog's people frame order).
            #define FRAME_STAND 0u
            #define FRAME_WALK 1u
            #define FRAME_IDLE 3u

            #define FRAME_WIDTH_PX 8.0
            #define FRAME_HEIGHT_PX 16.0
            // Columns a person takes inside a unit (INSIDE_PERSON_COLUMNS in peopleLayer.ts).
            #define INSIDE_PERSON_COLUMNS 2.0
            #define WALK_FRAME_MS 200.0
            // IDLE_FRAME_MS in peopleLayer.ts.
            #define IDLE_FRAME_MS 500.0

            // GUEST_TINT #ffe9a8 (peopleLayer.ts), STRESS_PINK #f07aa8 and STRESS_RED #d81e2a (stressPalette.ts), sRGB.
            static const float3 GuestTint = float3(255.0, 233.0, 168.0) / 255.0;
            static const float3 StressPink = float3(240.0, 122.0, 168.0) / 255.0;
            static const float3 StressRed = float3(216.0, 30.0, 42.0) / 255.0;
            // How far a stressed person's color moves toward the stress color.
            #define STRESS_MIX 0.35

            struct Attributes
            {
                float3 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                uint instanceID : SV_InstanceID;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                // Art pixels from the frame's bottom-left corner, mirrored for a person facing left.
                float2 artPixels : TEXCOORD0;
                // Look index, frame offset, record bits.
                nointerpolation uint3 data : TEXCOORD1;
            };

            // idlePhase of peopleLayer.ts over "p" + id: a small number, so people who stand together do not breathe in step.
            uint IdlePhase(uint id)
            {
                uint digits = InsideDigits(id);
                uint hash = 0u;
                for (uint index = 0u; index <= digits; index++)
                {
                    hash = (hash * 31u + InsideIdChar(id, index, digits)) % 1009u;
                }
                return hash;
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                PersonRecord person = _People[input.instanceID];
                PersonLook look = _Looks[person.look];
                uint mode = person.bits & 7u;
                bool escalator = (person.bits & BIT_ESCALATOR) != 0u;
                bool facingLeft = (person.bits & BIT_FACING_LEFT) != 0u;
                float2 from = float2(person.fromX, person.fromY);
                float2 to = float2(person.toX, person.toY);
                float2 feet = lerp(from, to, _LerpT);
                bool walking = mode == MODE_WALK || (mode == MODE_STAIRS && !escalator);
                bool idle = mode == MODE_WAIT || (mode == MODE_STAIRS && escalator);
                float z = Z_CORRIDOR;

                if ((person.bits & BIT_LANDING) != 0u)
                {
                    // Off a flight: from the last pose to the flight's exit, then on along the floor,
                    // each stretch taking its share of the publish by length.
                    float2 exitPoint = float2(asfloat(person.span), person.toY);
                    float flight = length(exitPoint - from);
                    float floorRun = abs(to.x - exitPoint.x);
                    float along = _LerpT * (flight + floorRun);
                    if (flight + floorRun <= 0.0)
                    {
                        feet = to;
                    }
                    else if (along < flight)
                    {
                        feet = from + (exitPoint - from) * (along / flight);
                        if (abs(exitPoint.x - from.x) > 1e-4) facingLeft = exitPoint.x < from.x;
                        // An escalator carries its riders; on stairs they climb.
                        walking = !escalator;
                        idle = escalator;
                    }
                    else
                    {
                        feet = exitPoint + (to - exitPoint) * ((along - flight) / max(floorRun, 1e-6));
                        if (abs(to.x - exitPoint.x) > 1e-4) facingLeft = to.x < exitPoint.x;
                    }
                }
                else if (mode == MODE_INSIDE)
                {
                    uint width = (person.span >> 16) & 0xFFu;
                    if (width == 0u)
                    {
                        // No unit holds the person: drawn nowhere, as the web skips them.
                        output.positionCS = float4(2.0, 2.0, 2.0, 1.0);
                        output.artPixels = 0.0;
                        output.data = 0u;
                        return output;
                    }
                    float3 inside = InsideLook(person.id, person.span & 0xFFFFu, width, _AnimMs, INSIDE_PERSON_COLUMNS);
                    // InsideLook gives the left edge; the feet are half a column right of it.
                    feet.x = inside.x + 0.5;
                    facingLeft = inside.y > 0.5;
                    walking = inside.z > 0.5;
                    idle = !walking;
                    z = Z_INSIDE;
                }
                else if (mode == MODE_RIDE)
                {
                    z = Z_RIDE;
                }

                uint frame = FRAME_STAND;
                if (walking)
                {
                    frame = FRAME_WALK + (uint)floor(_AnimMs / WALK_FRAME_MS) % 2u;
                }
                else if (idle)
                {
                    frame = FRAME_IDLE + ((uint)floor(_AnimMs / IDLE_FRAME_MS) + IdlePhase(person.id)) % 2u;
                }

                // The stretched frame covers whole art pixels: its left edge is rounded to one, as PersonRig.place does.
                float widthPx = FRAME_WIDTH_PX * look.scaleX;
                float heightPx = FRAME_HEIGHT_PX * look.scaleY;
                float leftPx = floor(feet.x / TOWER_ART_PIXEL - widthPx * 0.5 + 0.5);
                float3 positionWS = float3(
                    (leftPx + input.positionOS.x * widthPx) * TOWER_ART_PIXEL,
                    feet.y + input.positionOS.y * heightPx * TOWER_ART_PIXEL,
                    z);
                float u = facingLeft ? 1.0 - input.uv.x : input.uv.x;

                output.positionCS = TransformWorldToHClip(positionWS);
                output.artPixels = float2(u * FRAME_WIDTH_PX, input.uv.y * FRAME_HEIGHT_PX);
                output.data = uint3(person.look, frame, person.bits);
                return output;
            }

            float3 UnpackRgb(uint packed)
            {
                return SRGBToLinear(float3((packed >> 16) & 0xFFu, (packed >> 8) & 0xFFu, packed & 0xFFu) / 255.0);
            }

            // Puts one layer over what is stacked so far. The point stays inside the frame: SpriteUv
            // repeats a sprite, and at the frame's top or right edge it would read the opposite edge.
            void Stack(inout float4 color, uint sprite, float3 tint, float2 artPixels)
            {
                float2 inside = clamp(artPixels, 0.001, float2(FRAME_WIDTH_PX, FRAME_HEIGHT_PX) - 0.001);
                float4 layer = SAMPLE_TEXTURE2D(_Atlas, sampler_Atlas, SpriteUv(sprite, inside));
                layer.rgb *= tint;
                color.rgb = lerp(color.rgb, layer.rgb, layer.a);
                color.a = layer.a + color.a * (1.0 - layer.a);
            }

            float4 Frag(Varyings input) : SV_Target
            {
                PersonLook look = _Looks[input.data.x];
                uint frame = input.data.y;
                uint bits = input.data.z;
                float4 color = 0.0;
                Stack(color, look.pantsFrame + frame, UnpackRgb(look.pants), input.artPixels);
                Stack(color, look.shirtFrame + frame, UnpackRgb(look.shirt), input.artPixels);
                Stack(color, look.skinFrame + frame, UnpackRgb(look.skin), input.artPixels);
                Stack(color, look.hairFrame + frame, UnpackRgb(look.hair), input.artPixels);
                Stack(color, look.fixedFrame + frame, 1.0, input.artPixels);
                clip(color.a - 0.5);

                uint stress = (bits >> 4) & 3u;
                if ((bits & BIT_GUEST) != 0u)
                {
                    color.rgb *= SRGBToLinear(GuestTint);
                }
                else if (stress > 0u)
                {
                    color.rgb = lerp(color.rgb, SRGBToLinear(stress == 1u ? StressPink : StressRed), STRESS_MIX);
                }
                return float4(TowerLit(color.rgb, float3(0.0, 0.0, -1.0), 0.0), 1.0);
            }
            ENDHLSL
        }
    }
}
