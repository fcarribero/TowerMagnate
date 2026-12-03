// The rain: two sheets of the web's rain tile (thin slanted streaks), one in front of the tower at
// z = -20 and one behind it at z = 60. Each sheet is one quad that RainRenderer stretches over the view
// at its depth. The tile is laid in world space at its art size on the tower front, so the near sheet's
// drops show bigger and pan faster than the tower and the far sheet's smaller and slower. The offset
// (art pixels, x to the right and y down as the web's tilePosition) and the alpha come from WeatherLook.
// Unlit, alpha blended after the other transparent draws. The streak texels write their sheet's depth
// (the gaps between streaks are clipped), and the renderer copies the depth after the transparent
// draws, so depth of field sees each streak at its sheet's distance: the near sheet stays sharp and
// the far one is barely blurred, instead of taking the sky's blur.
Shader "TowerMagnate/Rain"
{
    Properties
    {
        _RainTile ("Rain tile", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+100" }

        Pass
        {
            Name "Rain"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite On
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_RainTile);
            // sampler_PointRepeat comes from URP's GlobalSamplers.hlsl.

            // Per sheet: left, bottom, width and height of its quad in world units.
            float4 _RainSheets[2];
            // z of the near and the far sheet; tile size in art pixels; art pixels per world unit.
            float4 _RainDepths;
            // x and y offset of the tile in art pixels (y down); the sheets' alpha.
            float4 _RainScroll;

            struct Attributes
            {
                float3 positionOS : POSITION;
                uint instanceID : SV_InstanceID;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 tilePixels : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                uint sheet = min(input.instanceID, 1u);
                float4 rect = _RainSheets[sheet];
                float z = sheet == 0u ? _RainDepths.x : _RainDepths.y;
                float2 world = rect.xy + input.positionOS.xy * rect.zw;
                Varyings output;
                output.positionCS = TransformWorldToHClip(float3(world, z));
                // Art pixels with y down, as the web tile; the far sheet is half a tile off so the sheets do not line up.
                float2 pixels = float2(world.x, -world.y) * _RainDepths.w + sheet * 0.5 * _RainDepths.z;
                output.tilePixels = pixels - _RainScroll.xy;
                return output;
            }

            float4 Frag(Varyings input) : SV_Target
            {
                float size = _RainDepths.z;
                float2 texel = floor(input.tilePixels);
                // Row 0 of the texture is the web canvas's top row.
                float2 uv = (texel - size * floor(texel / size) + 0.5) / size;
                float4 streak = SAMPLE_TEXTURE2D_LOD(_RainTile, sampler_PointRepeat, float2(uv.x, uv.y), 0);
                float alpha = streak.a * _RainScroll.z;
                clip(alpha - 0.002);
                return float4(streak.rgb, alpha);
            }
            ENDHLSL
        }
    }
}
