#ifndef FSIM_SIMPLE_SURFACE_INCLUDED
#define FSIM_SIMPLE_SURFACE_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

// Luz barata para os materiais leves do terreno e da agua: so a parte difusa. Os materiais originais tem Smoothness 0,
// entao quase nao ha brilho a perder.

#define NOISE_CELLS 128.0 // iguais ao SimpleNoise.cs
#define SLOPE_RANGE 2.5

half3 AmbientLight(float3 normal) { return SampleSH(normal); }

half3 SimpleSurface(half3 albedo, half3 normal, float3 positionWS, float4 positionCS, half3 ambient)
{
    #if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE)
        Light sun = GetMainLight(TransformWorldToShadowCoord(positionWS));
    #else
        Light sun = GetMainLight();
    #endif
    half3 light = ambient + sun.color * (saturate(dot(normal, sun.direction)) * sun.shadowAttenuation);

    #if defined(_ADDITIONAL_LIGHTS)
        InputData inputData = (InputData)0;
        inputData.positionWS = positionWS;
        inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(positionCS);
        uint lights = GetAdditionalLightsCount();
        LIGHT_LOOP_BEGIN(lights)
            Light extra = GetAdditionalLight(lightIndex, positionWS);
            light += extra.color * (saturate(dot(normal, extra.direction)) * extra.distanceAttenuation);
        LIGHT_LOOP_END
    #endif

    // Por pixel: a agua tem triangulos maiores que a distancia da neblina.
    float ahead = max(-TransformWorldToView(positionWS).z - _ProjectionParams.y, 0.0);
    // O material completo tira 4% da cor e devolve um pouco de reflexo fosco.
    return MixFog(light * (albedo * 0.96h + 0.01h), ComputeFogFactorZ0ToFar(ahead));
}

#endif
