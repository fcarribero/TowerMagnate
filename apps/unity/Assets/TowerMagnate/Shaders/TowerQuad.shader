// Instanced quads facing the camera (normal -z): doors, wall overlays, props, signs, site walls and scaffolding, the overlay checker and the event effects.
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

            // AnimationClock.WrappedMs (FrameGlobals): the clock an event effect's frames step on. An
            // animated quad's startMs is on the same wrapped clock (EffectRecord).
            float _AnimMs;

            // AnimationClock.NowMs modulo ConstructionReveal.ClockPeriodMs (FrameGlobals), the clock a
            // site reveal's startMs is stamped on. The simulation thread takes a reveal off its quad
            // once it has ended, long before the clock wraps.
            float _RevealMs;
            #define TOWER_REVEAL_PERIOD 4194304.0

            // constructionReveal.ts: BuildProgress, StaggerFor and RevealedHeight, as ConstructionReveal.cs.
            float BuildProgress(float elapsedMs)
            {
                float t = saturate(elapsedMs / 700.0);
                return 1.0 - (1.0 - t) * (1.0 - t);
            }

            float StaggerFor(float length)
            {
                return length <= 1.0 ? 0.0 : min(24.0, 500.0 / (length - 1.0));
            }

            float RevealedHeight(float height, float progress)
            {
                if (progress >= 1.0) return height;
                return min(floor(height * progress / 3.0) * 3.0, height);
            }

            // EffectRecord.FrameAt: an animated quad (frame count in flags bits 8-15, frame length in
            // 10 ms units in bits 16-31, never with the reveal flag) shows its sprite plus the frame
            // reached since startMs, the elapsed time taken modulo the clock's period.
            uint AnimatedSprite(QuadInstance quad)
            {
                uint frames = (quad.flags >> 8) & 0xFFu;
                if (frames == 0u || (quad.flags & TOWER_QUAD_REVEAL) != 0u) return quad.sprite;
                float length = (float)(quad.flags >> 16) * 10.0;
                float elapsed = _AnimMs - quad.startMs;
                if (elapsed < 0.0) elapsed += TOWER_REVEAL_PERIOD;
                return quad.sprite + (uint)floor(elapsed / length) % frames;
            }

            float4 Frag(Varyings input) : SV_Target
            {
                QuadInstance quad = _Instances[input.instance];
                float4 tint = UnpackRgba(quad.tint);
                // Art pixels of the quad from its bottom-left corner.
                float2 quadPixels = input.uv * quad.size / TOWER_ART_PIXEL;
                if ((quad.flags & TOWER_QUAD_CHECKER) != 0u)
                {
                    // The overlay checker: every other art pixel, in the overlay color.
                    clip(fmod(floor(quadPixels.x) + floor(quadPixels.y), 2.0) - 0.5);
                    return float4(tint.rgb, 1.0);
                }
                float4 albedo;
                if ((quad.flags & TOWER_QUAD_FLAT) != 0u)
                {
                    albedo = tint;
                }
                else if ((quad.flags & TOWER_QUAD_CROPPED) != 0u)
                {
                    // The bottom of the sprite at its own pixel size, cut where the quad ends; a site's
                    // wall blends its day and night sprites as a unit's box does.
                    if ((quad.flags & TOWER_QUAD_NIGHT_SPRITE) != 0u)
                        albedo = SampleSprite(quad.sprite & 0xFFFFu, quad.sprite >> 16, quadPixels) * tint;
                    else
                        albedo = SAMPLE_TEXTURE2D(_Atlas, sampler_Atlas, SpriteUv(quad.sprite, quadPixels)) * tint;
                }
                else
                {
                    uint sprite = AnimatedSprite(quad);
                    if ((quad.flags & TOWER_QUAD_NIGHT_SPRITE) != 0u)
                    {
                        // A stair or escalator: day and night sprites of the same size, blended as a unit's box.
                        float4 dayRect = _UvRects[quad.sprite & 0xFFFFu];
                        float2 daySize = round((dayRect.zw - dayRect.xy) / _AtlasTexel.xy) + 1.0;
                        albedo = SampleSprite(quad.sprite & 0xFFFFu, quad.sprite >> 16, input.uv * daySize);
                    }
                    else
                    {
                        float4 rect = _UvRects[sprite];
                        float2 spriteSize = round((rect.zw - rect.xy) / _AtlasTexel.xy) + 1.0;
                        albedo = SAMPLE_TEXTURE2D(_Atlas, sampler_Atlas, SpriteUv(sprite, input.uv * spriteSize));
                    }
                    // A shaded prop's tint is its room's shade, not a multiply.
                    if ((quad.flags & TOWER_QUAD_SHADED) == 0u) albedo *= tint;
                }
                if ((quad.flags & TOWER_QUAD_REVEAL) != 0u)
                {
                    // A site's new stage rising column by column over what the stage before showed.
                    float height = round(quad.size.y / TOWER_ART_PIXEL);
                    float before = (float)(quad.flags >> 16);
                    float column = floor(input.uv.x * quad.size.x);
                    // Elapsed time modulo the clock's period (ConstructionReveal.ElapsedMs).
                    float elapsed = _RevealMs - quad.startMs;
                    if (elapsed < 0.0) elapsed += TOWER_REVEAL_PERIOD;
                    float progress = BuildProgress(elapsed - column * StaggerFor(round(quad.size.x)));
                    float shown = before + RevealedHeight(height - before, progress);
                    float row = floor(quadPixels.y);
                    clip(shown - 0.5 - row);
                    // The build edge is flat BUILD_EDGE_COLOR (0xffd400), unlit, as the web draws it.
                    if (progress < 1.0 && row >= shown - 3.0) return float4(SRGBToLinear(float3(1.0, 212.0 / 255.0, 0.0)), 1.0);
                }
                clip(albedo.a - 0.5);
                if ((quad.flags & TOWER_QUAD_SHADED) != 0u) albedo.rgb = ApplyRoomShade(albedo.rgb, quad.tint);
                // Event effects keep their art colors day and night, as the web's event layer; their bright
                // texels (fire, flames) add emission past the bloom threshold in the HDR target.
                if ((quad.flags & TOWER_QUAD_UNLIT) != 0u) return float4(albedo.rgb + EffectEmission(albedo.rgb), 1.0);
                return float4(TowerLit(albedo.rgb, float3(0.0, 0.0, -1.0), 0.0), 1.0);
            }
            ENDHLSL
        }
    }
}
