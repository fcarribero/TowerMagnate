#ifndef TOWER_PIXEL_ART_INCLUDED
#define TOWER_PIXEL_ART_INCLUDED

// Pixel-art sampling with a bilinear texture: the UV snaps to the texel centre, and only within one
// screen pixel of a texel edge does it slide across, so edges stay sharp at any scale without the
// shimmer of point sampling.
float2 PixelArtUv(float2 uv, float2 texelSize)
{
    float2 px = uv / texelSize;
    float2 w = fwidth(px);
    float2 f = frac(px);
    px = floor(px) + 0.5 + clamp((f - 0.5) / max(w, 1e-5), -0.5, 0.5);
    return px * texelSize;
}

#endif
