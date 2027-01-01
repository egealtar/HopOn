// Vignette and colour grading of the current mood, applied in the object shaders instead of a full-screen pass.
#ifndef HOPON_GRADE_INCLUDED
#define HOPON_GRADE_INCLUDED

#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

TEXTURE2D(_HopOnMood);
SAMPLER(sampler_HopOnMood);
half _HopOnMoodShare;

half3 HopOnVignette(half3 color, float4 positionCS)
{
    float2 away = (GetNormalizedScreenSpaceUV(positionCS) - 0.5) * 0.54;
    away.x *= _ScaledScreenParams.x / _ScaledScreenParams.y;
    half light = saturate(1.0 - dot(away, away));
    return color * light * light;
}

half3 HopOnGrade(half3 color, float4 positionCS)
{
    color = HopOnVignette(color, positionCS);
    if (_HopOnMoodShare <= 0.0)
    {
        return color;
    }
    return ApplyLut2D(TEXTURE2D_ARGS(_HopOnMood, sampler_HopOnMood), sqrt(saturate(color)), float3(1.0 / 1024.0, 1.0 / 32.0, 31.0));
}

#endif
