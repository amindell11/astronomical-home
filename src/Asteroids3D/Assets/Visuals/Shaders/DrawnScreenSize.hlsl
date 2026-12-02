#ifndef DRAWN_SCREEN_SIZE_INCLUDED
#define DRAWN_SCREEN_SIZE_INCLUDED

// Renderer bounds stand in for the object's size, seen down the plane normal.
float DrawnOnScreenRadius(float clipW, float projectionY)
{
    float2 extent = (unity_RendererBounds_Max - unity_RendererBounds_Min).xy;
    float pixelsPerUnit = abs(projectionY) * 0.5 * _ScaledScreenParams.y / clipW;
    return 0.5 * max(extent.x, extent.y) * pixelsPerUnit;
}

float DrawnOnScreenRadius(float clipW)
{
    return DrawnOnScreenRadius(clipW, UNITY_MATRIX_P[1][1]);
}

#endif
