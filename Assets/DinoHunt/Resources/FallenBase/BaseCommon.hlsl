// Shared by the fallen base's shaders: the storm sky, and haze that takes its colour from it.
#ifndef DINOHUNT_BASE_COMMON
#define DINOHUNT_BASE_COMMON

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

float3 _BaseSunDirection; // towards the sun
float3 _BaseGlow;         // light of the gap under the clouds
float3 _BaseHaze;         // haze looking away from the sun

// Sky without cloud detail. BaseLook.SkyAt in C# is the same sum, for the reflection cube.
half3 SkyGradient(float3 d)
{
    float up = saturate(d.y);
    float sun = saturate(dot(d, _BaseSunDirection));
    float side = saturate(dot(normalize(d.xz + 1e-4), normalize(_BaseSunDirection.xz)) * 0.5 + 0.5);
    half3 c = lerp(_BaseHaze, half3(0.030, 0.040, 0.054), 1 - exp(-up * 4.5));
    c += _BaseGlow * exp(-abs(d.y - 0.035) * 11) * pow(side, 5) * 0.75;
    return c + _BaseGlow * (pow(sun, 24) * 0.35 + pow(sun, 400) * 3);
}

half3 HazeColor(float3 viewDir) // from the eye outwards
{
    float side = saturate(dot(normalize(viewDir.xz + 1e-4), normalize(_BaseSunDirection.xz)));
    return _BaseHaze + _BaseGlow * pow(side, 6) * 0.22;
}

half3 MixHaze(half3 color, float3 positionWS)
{
    float3 v = positionWS - _WorldSpaceCameraPos;
    float distance = length(v) * unity_FogParams.x; // density as set by RenderSettings
    return lerp(HazeColor(v / max(length(v), 1e-3)), color, saturate(exp2(-distance * distance)));
}
#endif
