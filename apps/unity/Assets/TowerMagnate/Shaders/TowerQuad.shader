// Instanced quads facing the camera (normal -z): doors, wall overlays, props and, later, signs.
// Each instance stretches the unit quad from its origin by its size and shows one whole sprite.
Shader "TowerMagnate/TowerQuad"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" }

        Pass
        {
            Name "TowerQuad"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag

            #include "TowerCommon.hlsl"

            StructuredBuffer<QuadInstance> _Instances;

            struct Attributes
            {
                float3 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                uint instanceID : SV_InstanceID;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                nointerpolation uint instance : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                QuadInstance quad = _Instances[input.instanceID];
                float3 positionWS = quad.origin + float3(input.positionOS.xy * quad.size, 0.0);
                float2 uv = input.uv;
                if ((quad.flags & TOWER_QUAD_FLIP_X) != 0u) uv.x = 1.0 - uv.x;

                Varyings output;
                output.positionCS = TransformWorldToHClip(positionWS);
                output.uv = uv;
                output.instance = input.instanceID;
                return output;
            }

            float4 Frag(Varyings input) : SV_Target
            {
                QuadInstance quad = _Instances[input.instance];
                float4 rect = _UvRects[quad.sprite];
                float2 spriteSize = round((rect.zw - rect.xy) / _AtlasTexel.xy) + 1.0;
                float4 albedo = SAMPLE_TEXTURE2D(_Atlas, sampler_Atlas, SpriteUv(quad.sprite, input.uv * spriteSize));
                // A shaded prop's tint is its room's shade, not a multiply.
                bool shaded = (quad.flags & TOWER_QUAD_SHADED) != 0u;
                if (!shaded) albedo *= UnpackRgba(quad.tint);
                clip(albedo.a - 0.5);
                if (shaded) albedo.rgb = ApplyRoomShade(albedo.rgb, quad.tint);
                return float4(TowerLit(albedo.rgb, float3(0.0, 0.0, -1.0), 0.0), 1.0);
            }
            ENDHLSL
        }
    }
}
