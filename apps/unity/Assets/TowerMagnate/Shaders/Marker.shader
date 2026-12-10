// The world markers (MarkerRenderer): flat colored quads in the overlay plane, one instance per
// MarkerQuad. A quad with outline 0 is a fill; above 0 only a line that wide (in art pixels) inside
// its edge is drawn; below 0 a line that wide from its first corner to its second (a slanted leg of
// the selection's path). Instances from _GhostCount up to _SelectionStart are unused slots of the
// ghost's range and collapse. They blend over what is behind them and write depth, drawn after the other
// transparents (the sky objects, the heat overlay and the rain at Transparent+100), so those show
// through the fill. URP_Renderer copies the depth for the depth of field after the transparents
// (m_CopyDepthMode 1, which Rain.shader relies on too), so a marker gets the blur of z = -1, in focus
// with the tower front, also where only the sky is behind it (the sky writes no depth).
Shader "Hidden/TowerMagnate/Marker"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+110" }

        Pass
        {
            Name "Marker"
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
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            // Matches MarkerQuad in Core/Ui/MarkerQuad.cs: 32 bytes.
            struct MarkerQuad
            {
                float3 minCorner;
                float3 maxCorner;
                uint color;
                float outline;
            };

            // WorldMap.ArtPixel: one art pixel in world units.
            #define MARKER_ART_PIXEL (1.0 / 12.0)

            StructuredBuffer<MarkerQuad> _Markers;
            // MarkerRenderer: the ghost's quads in use, and where the selection's range starts.
            int _GhostCount;
            int _SelectionStart;

            struct Attributes
            {
                float3 positionOS : POSITION;
                uint instanceID : SV_InstanceID;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                // Art pixels from the quad's first corner (minCorner).
                float2 pixels : TEXCOORD0;
                nointerpolation uint instance : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                int instance = (int)input.instanceID;
                if (instance >= _GhostCount && instance < _SelectionStart)
                {
                    output.positionCS = float4(2.0, 2.0, 2.0, 1.0);
                    output.pixels = 0.0;
                    output.instance = input.instanceID;
                    return output;
                }
                MarkerQuad quad = _Markers[input.instanceID];
                float2 size = quad.maxCorner.xy - quad.minCorner.xy;
                float3 positionWS = float3(quad.minCorner.xy + input.positionOS.xy * size, quad.minCorner.z);

                output.positionCS = TransformWorldToHClip(positionWS);
                output.pixels = input.positionOS.xy * size / MARKER_ART_PIXEL;
                output.instance = input.instanceID;
                return output;
            }

            float4 Frag(Varyings input) : SV_Target
            {
                MarkerQuad quad = _Markers[input.instance];
                float2 size = (quad.maxCorner.xy - quad.minCorner.xy) / MARKER_ART_PIXEL;
                if (quad.outline > 0.0)
                {
                    float2 inside = min(input.pixels, size - input.pixels);
                    clip(quad.outline - min(inside.x, inside.y));
                }
                else if (quad.outline < 0.0)
                {
                    // The distance from the line through both corners, in art pixels.
                    float distance = abs(input.pixels.x * size.y - input.pixels.y * size.x) / max(length(size), 1e-4);
                    clip(-quad.outline * 0.5 - distance);
                }
                uint packed = quad.color;
                float4 srgb = float4(packed & 0xFFu, (packed >> 8) & 0xFFu, (packed >> 16) & 0xFFu, packed >> 24) / 255.0;
                return float4(SRGBToLinear(srgb.rgb), srgb.a);
            }
            ENDHLSL
        }
    }
}
