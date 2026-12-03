// The sky behind everything: one camera-locked triangle that covers the screen. Each pixel takes
// SKY_STOPS (skyRows.ts) at the altitude where its view ray crosses z = 0, mixed from the phase's from
// look to its to look, so the sky matches the web client's by altitude. The weather's overcast color is
// mixed over it in sRGB at its alpha, as the web lays its overcast rectangle. Drawn first, without depth.
Shader "TowerMagnate/Sky"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Background" "Queue" = "Background" "PreviewType" = "Skybox" }

        Pass
        {
            Name "Sky"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite Off
            ZTest Always

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            #define SKY_MAX_STOPS 16

            // The stops of the from look (0 to 15) and of the to look (16 to 31): sRGB color 0 to 1 in xyz, altitude in w.
            float4 _SkyStops[2 * SKY_MAX_STOPS];
            // x: stops of the from look, y: stops of the to look, z: the mix, w: world y of altitude 1.
            float4 _SkyLooks;
            // The view on z = 0: centre x and y, half width and half height in world units.
            float4 _SkyFront;
            // The weather's overcast: OVERCAST_COLOR (sRGB 0 to 1) in xyz and its alpha in w, laid over the gradient.
            float4 _SkyOvercast;

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float frontY : TEXCOORD0;
            };

            Varyings Vert(uint vertexID : SV_VertexID)
            {
                // A triangle over the whole screen: (-1, -1), (3, -1), (-1, 3).
                float2 ndc = float2((vertexID << 1) & 2, vertexID & 2) * 2.0 - 1.0;
                Varyings output;
                #if UNITY_REVERSED_Z
                output.positionCS = float4(ndc, 0.0, 1.0);
                #else
                output.positionCS = float4(ndc, 1.0, 1.0);
                #endif
                // Clip y points up on screen whatever the target's flip: projection flips are handled by
                // _ProjectionParams.x, which is -1 when the render target is flipped.
                float up = ndc.y * _ProjectionParams.x;
                output.frontY = _SkyFront.y + up * _SkyFront.w;
                return output;
            }

            float3 LookColor(int first, int count, float altitude)
            {
                float3 color = _SkyStops[first + count - 1].rgb;
                [loop]
                for (int i = 1; i < count; i++)
                {
                    float4 upper = _SkyStops[first + i];
                    float4 lower = _SkyStops[first + i - 1];
                    if (altitude <= upper.w)
                    {
                        float k = (altitude - lower.w) / max(upper.w - lower.w, 1e-6);
                        return lerp(lower.rgb, upper.rgb, k);
                    }
                }
                return color;
            }

            float4 Frag(Varyings input) : SV_Target
            {
                float altitude = saturate(input.frontY / _SkyLooks.w);
                float3 from = LookColor(0, (int)_SkyLooks.x, altitude);
                float3 to = LookColor(SKY_MAX_STOPS, (int)_SkyLooks.y, altitude);
                float3 sky = lerp(lerp(from, to, _SkyLooks.z), _SkyOvercast.rgb, _SkyOvercast.w);
                return float4(SRGBToLinear(sky), 1.0);
            }
            ENDHLSL
        }
    }
}
