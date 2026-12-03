// The dev heat overlay: one quad over the whole map in the overlay plane. _Heat holds a byte per
// cell (column, level index); _Ramp turns the byte into the web's heat color and alpha.
Shader "TowerMagnate/HeatOverlay"
{
    Properties
    {
        _Heat ("Heat", 2D) = "black" {}
        _Ramp ("Ramp", 2D) = "black" {}
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }

        Pass
        {
            Name "HeatOverlay"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_Heat);
            SAMPLER(sampler_Heat);
            TEXTURE2D(_Ramp);
            SAMPLER(sampler_Ramp);

            struct Attributes
            {
                float3 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.uv = input.uv;
                return output;
            }

            float4 Frag(Varyings input) : SV_Target
            {
                float value = SAMPLE_TEXTURE2D(_Heat, sampler_Heat, input.uv).r;
                // The ramp has a texel per byte value.
                float4 color = SAMPLE_TEXTURE2D(_Ramp, sampler_Ramp, float2((value * 255.0 + 0.5) / 256.0, 0.5));
                clip(color.a - 0.001);
                return color;
            }
            ENDHLSL
        }
    }
}
