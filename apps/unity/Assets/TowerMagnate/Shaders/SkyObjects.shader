// The sky objects: stars, the sun, the moon and the clouds, each a quad with its place given on the
// tower front (z = 0) and drawn on its far plane z, scaled from the anchor by CityLayout.PlaneScale(z, d)
// = (d + z) / d so on screen it keeps its art size. Sideways the anchor is a fixed world x
// (SkyRenderer.AnchorX), so the object stands still on its plane and a pan moves it 1 / scale as far
// as the tower; up and down the anchor is the camera's y, so it keeps its altitude over the gradient.
// Alpha blended in buffer order, which SkyRenderer keeps far first: stars, sun, moon, clouds by z.
Shader "TowerMagnate/SkyObjects"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }

        Pass
        {
            Name "SkyObjects"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag

            #include "TowerCommon.hlsl"

            // Matches SkyQuad in Scene/Sky/SkyRenderer.cs: 32 bytes.
            struct SkyQuad
            {
                float2 front;
                float2 size;
                float z;
                uint sprite;
                uint tint;
                uint flags;
            };

            #define SKY_QUAD_FLIP_X 1u
            #define SKY_QUAD_FLAT 2u

            StructuredBuffer<SkyQuad> _SkyQuads;
            // The anchor x (SkyRenderer.AnchorX), the camera's centre y on z = 0, and its distance to z = 0.
            float4 _SkyCamera;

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
                SkyQuad quad = _SkyQuads[input.instanceID];
                float2 front = quad.front + input.positionOS.xy * quad.size;
                float scale = (_SkyCamera.z + quad.z) / _SkyCamera.z;
                float3 positionWS = float3(_SkyCamera.xy + (front - _SkyCamera.xy) * scale, quad.z);
                float2 uv = input.uv;
                if ((quad.flags & SKY_QUAD_FLIP_X) != 0u) uv.x = 1.0 - uv.x;

                Varyings output;
                output.positionCS = TransformWorldToHClip(positionWS);
                output.uv = uv;
                output.instance = input.instanceID;
                return output;
            }

            float4 Frag(Varyings input) : SV_Target
            {
                SkyQuad quad = _SkyQuads[input.instance];
                float4 tint = UnpackRgba(quad.tint);
                float4 rect = _UvRects[quad.sprite];
                float2 spriteSize = round((rect.zw - rect.xy) / _AtlasTexel.xy) + 1.0;
                float4 texel = SAMPLE_TEXTURE2D(_Atlas, sampler_Atlas, SpriteUv(quad.sprite, input.uv * spriteSize));
                if ((quad.flags & SKY_QUAD_FLAT) != 0u) texel = float4(1.0, 1.0, 1.0, 1.0);
                float alpha = (texel.a < 0.5 ? 0.0 : 1.0) * tint.a;
                clip(alpha - 0.004);
                return float4(texel.rgb * tint.rgb, alpha);
            }
            ENDHLSL
        }
    }
}
