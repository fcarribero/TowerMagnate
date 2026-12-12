// The stress view's dimmer (StressViewRenderer): one quad over the map rectangle _Rect (x, y, width,
// height in world units) in the overlay plane, black at _DimAlpha, so the tower behind it goes dark.
// Queue Transparent+104, after the tower and the people, before the silhouettes (+105), the world
// markers (+110) and the person marks (+111). It ignores depth, so nothing in the tower shows through.
Shader "Hidden/TowerMagnate/StressDim"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+104" }

        Pass
        {
            Name "StressDim"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite Off
            ZTest Always
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float4 _Rect;
            float _DimAlpha;

            struct Attributes
            {
                float3 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float2 world = _Rect.xy + input.positionOS.xy * _Rect.zw;
                output.positionCS = TransformWorldToHClip(float3(world, -3.5));
                return output;
            }

            float4 Frag(Varyings input) : SV_Target
            {
                return float4(0.0, 0.0, 0.0, _DimAlpha);
            }
            ENDHLSL
        }
    }
}
