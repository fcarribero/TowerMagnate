// The stress view's silhouettes (StressViewRenderer): the people buffer drawn a second time, placed
// as People.shader places it (PlacePerson, StackLayers of PeopleCommon.hlsl), every opaque texel of
// the frame in one color from black (no stress) to STRESS_RED #d81e2a (PersonWindowModel.StressRed)
// by PersonRecord.stress (the 0 to 10 score as 0 to 255). Queue Transparent+105, right after the
// dimmer (+104); it ignores depth, so a person shows over the dark tower wherever they are.
Shader "Hidden/TowerMagnate/StressPeople"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+105" }

        Pass
        {
            Name "StressPeople"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite Off
            ZTest Always
            Blend Off

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag

            #include "TowerCommon.hlsl"
            #include "PeopleCommon.hlsl"

            // STRESS_RED #d81e2a, sRGB.
            static const float3 SilhouetteRed = float3(216.0, 30.0, 42.0) / 255.0;

            StructuredBuffer<PersonRecord> _People;
            StructuredBuffer<PersonLook> _Looks;
            float _LerpT;
            float _AnimMs;

            struct Attributes
            {
                float3 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                uint instanceID : SV_InstanceID;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 artPixels : TEXCOORD0;
                // Look index, frame offset, stress 0 to 255.
                nointerpolation uint3 data : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                PersonRecord person = _People[input.instanceID];
                PersonLook look = _Looks[person.look];
                float3 positionWS;
                float2 artPixels;
                uint frame;
                if (!PlacePerson(person, look, input.positionOS, input.uv, _LerpT, _AnimMs, positionWS, artPixels, frame))
                {
                    output.positionCS = float4(2.0, 2.0, 2.0, 1.0);
                    output.artPixels = 0.0;
                    output.data = 0u;
                    return output;
                }
                output.positionCS = TransformWorldToHClip(positionWS);
                output.artPixels = artPixels;
                output.data = uint3(person.look, frame, person.stress);
                return output;
            }

            float4 Frag(Varyings input) : SV_Target
            {
                PersonLook look = _Looks[input.data.x];
                float4 color = StackLayers(look, input.data.y, input.artPixels);
                clip(color.a - 0.5);
                float shade = saturate(input.data.z / 255.0);
                return float4(SRGBToLinear(SilhouetteRed * shade), 1.0);
            }
            ENDHLSL
        }
    }
}
