// The marks that hang over people (PersonMarkRenderer): the people buffer drawn a second time, one
// quad per record. A record without the followed bit (14) or the requester bit (15) collapses to a
// point outside the view, so the draw costs a vertex shader run per person and nothing else. A
// marked record is placed with PlacePerson of PeopleCommon.hlsl, the same lerp and inside walk as
// People.shader, and its quad covers the art pixels from 2 to 14 over the head, 5 to the left of the
// head's middle and 6 to the right. The fragment shader draws, in art pixels:
//   - followed: the 3 x 2 lamp mark (#f2d36b, followedMarker.ts) 2 pixels over the head;
//   - requester: the 11 x 8 balloon of requestBalloons.ts, its tail 3 pixels over the head, white
//     inside a #1b1b2a edge, with a #e0452b exclamation mark.
// Everything else is clipped. The marks are in the overlay plane (z = -1) with the world markers and,
// like them, blend after the other transparents and write depth, so they stay in focus over the sky
// (Marker.shader). Queue Transparent+111 draws them after the markers (Transparent+110): a balloon
// covers the selection arrow, as the web's balloon layer is over its selection marker. The people
// draw at AlphaTest, long before.
Shader "Hidden/TowerMagnate/PersonMark"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+111" }

        Pass
        {
            Name "PersonMark"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite On
            ZTest LEqual
            Blend Off

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag

            #include "TowerCommon.hlsl"
            #include "PeopleCommon.hlsl"

            #define BIT_FOLLOWED 16384u
            #define BIT_REQUESTER 32768u

            // MarkerBuilder.Z: the overlay plane.
            #define MARK_Z -1.0
            // The quad in art pixels from the head's middle (x) and top (y, upward).
            #define MARK_LEFT -5.0
            #define MARK_RIGHT 6.0
            #define MARK_LOW 2.0
            #define MARK_HIGH 14.0

            // LAMP #f2d36b (followedMarker.ts), BALLOON_FILL #ffffff, BALLOON_EDGE #1b1b2a and MARK_COLOR #e0452b (requestBalloons.ts), sRGB.
            static const float3 Lamp = float3(242.0, 211.0, 107.0) / 255.0;
            static const float3 BalloonFill = float3(255.0, 255.0, 255.0) / 255.0;
            static const float3 BalloonEdge = float3(27.0, 27.0, 42.0) / 255.0;
            static const float3 BalloonMark = float3(224.0, 69.0, 43.0) / 255.0;

            StructuredBuffer<PersonRecord> _People;
            StructuredBuffer<PersonLook> _Looks;
            // The globals People.shader reads (FrameGlobals).
            float _LerpT;
            float _AnimMs;

            struct Attributes
            {
                float3 positionOS : POSITION;
                uint instanceID : SV_InstanceID;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                // Art pixels right of the head's middle and up from its top.
                float2 local : TEXCOORD0;
                nointerpolation uint marks : TEXCOORD1;
            };

            Varyings Collapsed()
            {
                Varyings output;
                output.positionCS = float4(2.0, 2.0, 2.0, 1.0);
                output.local = 0.0;
                output.marks = 0u;
                return output;
            }

            Varyings Vert(Attributes input)
            {
                PersonRecord person = _People[input.instanceID];
                uint marks = person.bits & (BIT_FOLLOWED | BIT_REQUESTER);
                if (marks == 0u) return Collapsed();

                PersonLook look = _Looks[person.look];
                float3 corner;
                float2 artPixels;
                uint frame;
                // The top left corner of the person's stretched frame.
                if (!PlacePerson(person, look, float3(0.0, 1.0, 0.0), float2(0.0, 1.0), _LerpT, _AnimMs, corner, artPixels, frame)) return Collapsed();

                // The head's middle and top in whole art pixels, as the web rounds the balloon's place.
                float leftPx = round(corner.x / TOWER_ART_PIXEL);
                float middlePx = leftPx + floor(FRAME_WIDTH_PX * look.scaleX * 0.5 + 0.5);
                float topPx = floor(corner.y / TOWER_ART_PIXEL + 0.5);
                float2 local = float2(lerp(MARK_LEFT, MARK_RIGHT, input.positionOS.x), lerp(MARK_LOW, MARK_HIGH, input.positionOS.y));

                Varyings output;
                output.positionCS = TransformWorldToHClip(float3((middlePx + local.x) * TOWER_ART_PIXEL, (topPx + local.y) * TOWER_ART_PIXEL, MARK_Z));
                output.local = local;
                output.marks = marks;
                return output;
            }

            float4 Frag(Varyings input) : SV_Target
            {
                int2 cell = (int2)floor(input.local);
                float3 color = 0.0;
                bool hit = false;
                if ((input.marks & BIT_REQUESTER) != 0u)
                {
                    // Rows counted up from the head: the balloon's body is rows 6 to 13, its tail rows 4 and 5.
                    if (cell.x == 0 && ((cell.y >= 9 && cell.y <= 11) || cell.y == 7))
                    {
                        color = BalloonMark;
                        hit = true;
                    }
                    else if (cell.x >= -4 && cell.x <= 4 && cell.y >= 7 && cell.y <= 12)
                    {
                        color = BalloonFill;
                        hit = true;
                    }
                    else if ((cell.x >= -5 && cell.x <= 5 && cell.y >= 6 && cell.y <= 13)
                        || (cell.y == 5 && cell.x >= -1 && cell.x <= 1)
                        || (cell.y == 4 && cell.x == 0))
                    {
                        color = BalloonEdge;
                        hit = true;
                    }
                }
                if (!hit && (input.marks & BIT_FOLLOWED) != 0u && cell.y >= 2 && cell.y <= 3 && cell.x >= -1 && cell.x <= 1)
                {
                    color = Lamp;
                    hit = true;
                }
                clip(hit ? 1.0 : -1.0);
                return float4(SRGBToLinear(color), 1.0);
            }
            ENDHLSL
        }
    }
}
