// Elevator cars in two instanced draws over one buffer of CarRecord. _Part 0 draws the car boxes: the
// unit cube stretched over the car (32 by 32 art pixels, 48 by 32 for express, z = 0.5 to 2.5),
// mirrored in z like an open-front room so its inside faces the camera, with the open car sprite on
// the back and side faces and the sprite's edge color on the floor and ceiling. _Part 1 draws two door
// leaf quads per car at z = 0.5 (instance 2n is car n's left leaf, 2n + 1 its right one), as wide as
// _LeafWidths says. Both lerp the car floor from fromY to toY by _LerpT, as the riders do (a car
// leaving a stop with its doors open waits for them first, CarBoxT), and light with TowerLit like the
// unit boxes.
Shader "TowerMagnate/Car"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" }

        Pass
        {
            Name "Car"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag

            #include "TowerCommon.hlsl"

            // Matches CarRecord in Core/Frames/CarRecord.cs: 32 bytes.
            struct CarRecord
            {
                float x;
                float fromY;
                float toY;
                uint shaftType;
                uint doorBits;
                uint load;
                uint carKey;
                uint pad;
            };

            StructuredBuffer<CarRecord> _Cars;
            // Each car's door leaf width in art pixels (ElevatorPlan.DoorLeafWidth), set every rendered frame.
            StructuredBuffer<float> _LeafWidths;
            // 0 at a frame's PeopleFromStep, 1 at its PeopleStep (RenderClock.T).
            float _LerpT;
            // 0 car boxes, 1 door leaves.
            float _Part;
            // The open car sprite of each shaft type (standard, service, express) in the transport atlas.
            float4 _CarSprites;
            // The edge color of each of those sprites, linear.
            float4 _CarEdgeStandard;
            float4 _CarEdgeService;
            float4 _CarEdgeExpress;
            // The door leaf color, linear.
            float4 _LeafColor;

            #define CAR_FRONT_Z 0.5
            #define CAR_BACK_Z 2.5
            #define CAR_HEIGHT_PX 32.0
            // World units the car's sides are pulled in from the shaft's (UnitGeometry.Inset).
            #define CAR_INSET 0.01
            #define SHAFT_EXPRESS 2u
            #define CAR_OPEN_AT_FROM 2u
            // The door opening inside the car sprite (doorOpeningOf in elevatorPlan.ts).
            #define DOOR_INSET_PX 3.0
            #define DOOR_TOP_PX 4.0
            #define DOOR_HEIGHT_PX 25.0

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 uv : TEXCOORD0;
                uint instanceID : SV_InstanceID;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                // Art pixels from the car's min corner.
                float3 artPixels : TEXCOORD2;
                // Car index, face, shaft type.
                nointerpolation uint3 data : TEXCOORD3;
            };

            float CarWidthPx(uint type) { return type == SHAFT_EXPRESS ? 48.0 : 32.0; }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                bool leaves = _Part > 0.5;
                uint index = leaves ? input.instanceID >> 1 : input.instanceID;
                CarRecord car = _Cars[index];
                float widthPx = CarWidthPx(car.shaftType);
                // CarOrigin: the car is as wide as its shaft, so it starts at the shaft's left column.
                float left = car.x;
                float floorY = lerp(car.fromY, car.toY, CarBoxT(car.fromY != car.toY && (car.doorBits & CAR_OPEN_AT_FROM) != 0u, _LerpT));
                float3 local = input.positionOS;
                float3 normal = input.normalOS;
                uint face = (uint)round(input.uv.x);
                float3 positionWS;
                if (leaves)
                {
                    float leafPx = _LeafWidths[index];
                    float openingPx = widthPx - 2.0 * DOOR_INSET_PX;
                    float leftPx = (input.instanceID & 1u) == 0u ? DOOR_INSET_PX : DOOR_INSET_PX + openingPx - leafPx;
                    float bottomPx = CAR_HEIGHT_PX - DOOR_TOP_PX - DOOR_HEIGHT_PX;
                    positionWS = float3(
                        left + (leftPx + local.x * leafPx) * TOWER_ART_PIXEL,
                        floorY + (bottomPx + local.y * DOOR_HEIGHT_PX) * TOWER_ART_PIXEL,
                        CAR_FRONT_Z);
                    normal = float3(0.0, 0.0, -1.0);
                    face = TOWER_FACE_FRONT;
                }
                else
                {
                    // Open front: a mirror in z turns the inside faces to the camera and culls the front.
                    local.z = 1.0 - local.z;
                    normal = float3(-normal.x, -normal.y, normal.z);
                    face = face == TOWER_FACE_FRONT ? TOWER_FACE_BACK : face == TOWER_FACE_BACK ? TOWER_FACE_FRONT : face;
                    // Pulled in from the shaft's side walls, so the car's sides never share their plane.
                    float3 boxMin = float3(left + CAR_INSET, floorY, CAR_FRONT_Z);
                    float3 boxSize = float3(widthPx * TOWER_ART_PIXEL - 2.0 * CAR_INSET, CAR_HEIGHT_PX * TOWER_ART_PIXEL, CAR_BACK_Z - CAR_FRONT_Z);
                    positionWS = boxMin + local * boxSize;
                }
                output.positionCS = TransformWorldToHClip(positionWS);
                output.positionWS = positionWS;
                output.normalWS = normal;
                output.artPixels = (positionWS - float3(left, floorY, CAR_FRONT_Z)) / TOWER_ART_PIXEL;
                output.data = uint3(index, face, car.shaftType);
                return output;
            }

            float4 EdgeColor(uint type)
            {
                return type == 0u ? _CarEdgeStandard : type == 1u ? _CarEdgeService : _CarEdgeExpress;
            }

            float4 Frag(Varyings input) : SV_Target
            {
                uint face = input.data.y;
                uint type = input.data.z;
                float3 normal = normalize(input.normalWS);
                if (_Part > 0.5)
                {
                    return float4(TowerLit(_LeafColor.rgb, normal, 0.0), 1.0);
                }
                uint sprite = (uint)round(type == 0u ? _CarSprites.x : type == 1u ? _CarSprites.y : _CarSprites.z);
                bool useSprite = face == TOWER_FACE_BACK || face == TOWER_FACE_LEFT || face == TOWER_FACE_RIGHT;
                float3 local = input.artPixels;
                float2 art = face <= TOWER_FACE_BACK ? local.xy : (face <= TOWER_FACE_RIGHT ? local.zy : local.xz);
                // Sampled on every pixel, so the derivatives in PixelArtUv stay outside flow control.
                float4 color = SampleSprite(sprite, sprite, art);
                float4 albedo = useSprite ? color : EdgeColor(type);
                // The open sprite is see-through in places; the car's inside wall shows its edge color there.
                if (albedo.a < 0.5) albedo = EdgeColor(type);
                return float4(TowerLit(albedo.rgb, normal, 0.0), 1.0);
            }
            ENDHLSL
        }
    }
}
