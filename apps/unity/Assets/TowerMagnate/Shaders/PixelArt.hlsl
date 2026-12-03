#ifndef TOWER_PIXEL_ART_INCLUDED
#define TOWER_PIXEL_ART_INCLUDED

// Pixel-art sampling with a bilinear texture: the UV snaps to the texel centre, and only within one
// screen pixel of a texel edge does it slide across, so edges stay sharp at any scale without the
// shimmer of point sampling.
float2 PixelArtUv(float2 uv, float2 texelSize)
{
    float2 px = uv / texelSize;
    float2 w = fwidth(px);
    // Texel edges are at whole numbers; away from the nearest edge the sample sits on a texel centre.
    float2 seam = floor(px + 0.5);
    px = seam + clamp((px - seam) / max(w, 1e-5), -0.5, 0.5);
    return px * texelSize;
}

#endif
