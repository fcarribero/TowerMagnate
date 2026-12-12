// The marks that hang over people (PersonMarkRenderer): the people buffer drawn a second time, one
// quad per record. A record without the followed bit (14), the requester bit (15) or the very
// stressed level (bits 4-5 at 2) collapses to a point outside the view, so the draw costs a vertex
// shader run per person and nothing else. A marked record is placed with PlacePerson of
// PeopleCommon.hlsl, the same lerp and inside walk as People.shader, and its quad covers the art
// pixels from 2 to 21 over the head, 8 to the left of the head's middle and 9 to the right. The
// fragment shader draws, in art pixels:
//   - followed: the 5 x 3 lamp mark (#f2d36b, followedMarker.ts) 3 pixels over the head;
//   - requester: the 17 x 12 balloon of requestBalloons.ts, its tail 6 pixels over the head, white
//     inside a #1b1b2a edge, with a #e0452b exclamation mark;
//   - very stressed: the stress icon (Resources/Marks/StressIcon.png, PersonMarkRenderer gives it as
//     _StressIcon), 10.5 art pixels wide, centred over the head, its bottom 3 pixels over it; it
//     covers the lamp.
// The balloon covers the stress icon where they meet.
// Everything else is clipped. The icon's soft edge blends over what is behind it. The marks are in the overlay plane (z = -3.5) with the world markers and,
// like them, blend after the other transparents and write depth, so they stay in focus over the sky
// (Marker.shader). Queue Transparent+111 draws them after the markers (Transparent+110): a balloon
// covers the tool markers. The selection arrow is at MarkerBuilder.ArrowZ, a hair in front, so its
// depth keeps it over every mark here. The people draw at AlphaTest, long before.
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
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag

            #include "TowerCommon.hlsl"
            #include "PeopleCommon.hlsl"

            #define BIT_FOLLOWED 16384u
            #define BIT_REQUESTER 32768u
            // Not a record bit: the very stressed level (bits 4-5 at 2), carried with the marks.
            #define MARK_STRESS 1u

            // MarkerBuilder.Z: the overlay plane.
            #define MARK_Z -3.5
            // The quad in art pixels from the head's middle (x) and top (y, upward).
            #define MARK_LEFT -8.0
            #define MARK_RIGHT 9.0
            #define MARK_LOW 2.0
            #define MARK_HIGH 21.0

            // LAMP #f2d36b (followedMarker.ts), BALLOON_FILL #ffffff, BALLOON_EDGE #1b1b2a and MARK_COLOR #e0452b (requestBalloons.ts), sRGB.
            static const float3 Lamp = float3(242.0, 211.0, 107.0) / 255.0;
            static const float3 BalloonFill = float3(255.0, 255.0, 255.0) / 255.0;
            static const float3 BalloonEdge = float3(27.0, 27.0, 42.0) / 255.0;
            static const float3 BalloonMark = float3(224.0, 69.0, 43.0) / 255.0;
            // The stress icon's box in art pixels from the head's middle and top: left, bottom, width,
            // height. StressIcon.png is 132 x 118 with a 2-texel clear border.
            static const float4 StressBox = float4(-5.25, 3.0, 10.5, 10.5 * 118.0 / 132.0);

            TEXTURE2D(_StressIcon);
            SAMPLER(sampler_StressIcon);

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
                if (((person.bits >> 4) & 3u) == 2u) marks |= MARK_STRESS;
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
                    // Rows counted up from the head: the balloon's body is rows 9 to 20 with a 2 pixel
                    // edge, its tail rows 6 to 8. The mark is a bar on rows 14 to 17 and a dot on 11 and 12.
                    if (cell.x == 0 && ((cell.y >= 14 && cell.y <= 17) || (cell.y >= 11 && cell.y <= 12)))
                    {
                        color = BalloonMark;
                        hit = true;
                    }
                    else if (cell.x >= -6 && cell.x <= 6 && cell.y >= 11 && cell.y <= 18)
                    {
                        color = BalloonFill;
                        hit = true;
                    }
                    else if ((cell.x >= -8 && cell.x <= 8 && cell.y >= 9 && cell.y <= 20)
                        || (cell.y == 8 && cell.x >= -2 && cell.x <= 2)
                        || (cell.y == 7 && cell.x >= -1 && cell.x <= 1)
                        || (cell.y == 6 && cell.x == 0))
                    {
                        color = BalloonEdge;
                        hit = true;
                    }
                }
                // Sampled outside the branches, so the mip level sees every pixel.
                float2 iconUv = (input.local - StressBox.xy) / StressBox.zw;
                float4 icon = SAMPLE_TEXTURE2D(_StressIcon, sampler_StressIcon, iconUv);
                float alpha = hit ? 1.0 : 0.0;
                // Linear, ready to return; the other marks fill `color` in sRGB.
                float3 linearColor = 0.0;
                bool linearSet = false;
                if (!hit && (input.marks & MARK_STRESS) != 0u && all(iconUv >= 0.0) && all(iconUv <= 1.0) && icon.a > 0.002)
                {
                    linearColor = icon.rgb;
                    linearSet = true;
                    alpha = icon.a;
                    hit = true;
                }
                if (!hit && (input.marks & BIT_FOLLOWED) != 0u && cell.y >= 3 && cell.y <= 5 && cell.x >= -2 && cell.x <= 2)
                {
                    color = Lamp;
                    alpha = 1.0;
                    hit = true;
                }
                clip(hit && alpha > 0.002 ? 1.0 : -1.0);
                return float4(linearSet ? linearColor : SRGBToLinear(color), alpha);
            }
            ENDHLSL
        }
    }
}
