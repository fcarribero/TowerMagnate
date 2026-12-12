// Instanced boxes: rooms, slabs, walls and flat back walls. Each instance stretches the unit cube from
// its min to its max corner. A face in the instance's sprite mask shows the sprite, anchored at the
// face's bottom-left corner and repeated; every other face takes the side color. An open-front box is
// mirrored in z, so its inner faces (back wall, side walls, floor, ceiling) face the camera and the
// front is culled away.
Shader "TowerMagnate/TowerBox"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" }

        Pass
        {
            Name "TowerBox"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag

            #include "TowerCommon.hlsl"

            StructuredBuffer<BoxInstance> _Instances;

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
                nointerpolation uint instance : TEXCOORD2;
                nointerpolation uint face : TEXCOORD3;
            };

            Varyings Vert(Attributes input)
            {
                BoxInstance box = _Instances[input.instanceID];
                float3 local = input.positionOS;
                float3 normal = input.normalOS;
                uint face = (uint)round(input.uv.x);
                if ((box.flags & TOWER_OPEN_FRONT) != 0u)
                {
                    // A mirror flips the winding: the faces seen from inside now face the camera.
                    local.z = 1.0 - local.z;
                    normal = float3(-normal.x, -normal.y, normal.z);
                    face = face == TOWER_FACE_FRONT ? TOWER_FACE_BACK : face == TOWER_FACE_BACK ? TOWER_FACE_FRONT : face;
                }
                float3 positionWS = box.boxMin + local * (box.boxMax - box.boxMin);

                Varyings output;
                output.positionCS = TransformWorldToHClip(positionWS);
                output.positionWS = positionWS;
                output.normalWS = normal;
                output.instance = input.instanceID;
                output.face = face;
                return output;
            }

            float4 Frag(Varyings input) : SV_Target
            {
                BoxInstance box = _Instances[input.instance];
                uint face = input.face;
                bool flatBack = face == TOWER_FACE_BACK && (box.flags & TOWER_FLAT_BACK) != 0u;
                bool useSprite = ((box.flags >> (8u + face)) & 1u) != 0u && box.backSprite != TOWER_NO_SPRITE && !flatBack;

                // Art pixels from the box's min corner, along the two axes of the face.
                float3 local = (input.positionWS - box.boxMin) / TOWER_ART_PIXEL;
                float2 art = face <= TOWER_FACE_BACK ? local.xy : (face <= TOWER_FACE_RIGHT ? local.zy : local.xz);
                // Sampled on every pixel, so the derivatives in PixelArtUv stay outside flow control.
                float4 day;
                float4 night;
                float4 sprite = SampleSpritePair(useSprite ? box.backSprite : 0u, useSprite ? box.nightSprite : 0u, art, day, night);

                float4 albedo = useSprite ? sprite : UnpackRgba(box.sideColor);
                clip(albedo.a - 0.5);
                albedo.rgb = ApplyRoomShade(albedo.rgb, box.shade);
                // A lit texel of a lights-on night sprite keeps its art color whatever the light, and the
                // brightest of them (lamps, glass) add light for bloom (units and lobby back walls alike).
                float3 light = TowerLight(normalize(input.normalWS));
                // A room's two side walls take the mean of the light on both, so they match whatever side the sun is on.
                bool roomSide = (box.flags & TOWER_OPEN_FRONT) != 0u && (face == TOWER_FACE_LEFT || face == TOWER_FACE_RIGHT);
                if (roomSide) light = 0.5 * (TowerLight(float3(1.0, 0.0, 0.0)) + TowerLight(float3(-1.0, 0.0, 0.0)));
                float3 emission = 0.0;
                if (useSprite && NightLit(box.backSprite, box.nightSprite, day, night))
                {
                    light = lerp(light, 1.0, _NightWeight);
                    emission = NightEmission(night);
                }
                return float4(albedo.rgb * light + emission, 1.0);
            }
            ENDHLSL
        }
    }
}
