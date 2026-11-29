#ifndef DRAWN_SCREEN_SIZE_INCLUDED
#define DRAWN_SCREEN_SIZE_INCLUDED

// Renderer bounds stand in for the object's size, seen down the plane normal.
float DrawnOnScreenRadius(float clipW)
{
    float2 extent = (unity_RendererBounds_Max - unity_RendererBounds_Min).xy;
    float pixelsPerUnit = abs(UNITY_MATRIX_P[1][1]) * 0.5 * _ScaledScreenParams.y / clipW;
    return 0.5 * max(extent.x, extent.y) * pixelsPerUnit;
}

#endif
