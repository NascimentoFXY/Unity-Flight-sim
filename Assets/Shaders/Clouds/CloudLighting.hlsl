#ifndef FSIM_CLOUD_LIGHTING_INCLUDED
#define FSIM_CLOUD_LIGHTING_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

// Compressao suave: o sol do projeto passa de 1 e nem toda qualidade usa HDR/tonemapping.
half3 CloudSoftClip(half3 c)
{
    // Por canal: luz muito forte tende ao branco, como numa camera.
    half3 over = max(c - 0.6h, 0.0h);
    return min(c, 0.6h) + 0.4h * (1.0h - exp(-over * 2.5h));
}

// Luz das nuvens, calculada no CloudLight.cs.
float4 _CloudSun;
float4 _CloudSky;
float4 _CloudGround;

// Clarao das cidades a noite: um mapa visto de cima, feito pelo CloudCityMap.cs.
TEXTURE2D(_CityLights); SAMPLER(sampler_CityLights);
float4 _CitySpace; // xy posicao da camera no mapa, z = 1 / tamanho do mapa, w = forca (0 = dia ou sem cidades)

// place: metros a partir da camera.
half3 CloudCityGlow(float2 place)
{
    if (_CitySpace.w <= 0.0) return 0.0h;
    return SAMPLE_TEXTURE2D_LOD(_CityLights, sampler_CityLights, _CitySpace.xy + place * _CitySpace.z, 0).rgb * _CitySpace.w;
}

// Neblina do horizonte, preenchida pelo CloudHaze.cs.
float4 _HazeColor;  // w = 1 / distancia da neblina
float4 _HazeSun;    // w = 1 / altura da faixa (inclinacao)
float4 _HazeSunDir;
half _HazeStrength; // 0 = ceu limpo, sem neblina

half3 CloudHazeColor(float3 dir)
{
    half toSun = dot(dir, _HazeSunDir.xyz);
    half wide = 0.5h + 0.5h * toSun;
    half tight = saturate(toSun);
    tight *= tight; tight *= tight; tight *= tight;
    return CloudSoftClip(_HazeColor.rgb + _HazeSun.rgb * (0.12h * wide * wide + 0.3h * tight * tight));
}

// 1 na linha do horizonte, 0 fora da faixa: olhando para cima ou para baixo nunca ha neblina.
half CloudHazeBand(float3 dir)
{
    return _HazeStrength * (1.0 - smoothstep(0.0, 1.0, abs(dir.y) / max(length(dir.xz), 1e-4) * _HazeSun.w));
}

// Cresce devagar no comeco e fecha de vez no fim. u = distancia alem do inicio / comprimento.
float CloudHazeDepth(float u)
{
    u = max(u, 0.0);
    return min(u + u * u * 0.5, 30.0);
}

// range: onde comeca e em quanto se adensa, em multiplos da distancia da neblina.
// Distancia entre 0 e 1 para caber em 8 bits, mais precisa de perto.
half EncodeCloudDistance(float distance) { return sqrt(distance / (distance + 8000.0)); }
float DecodeCloudDistance(float code) { code *= code; return 8000.0 * code / max(1.0 - code, 0.002); }

// Profundidade de um ponto a tantos metros a frente da camera. Alem do far clip, fica colada no fundo.
float CloudDeviceDepth(float forward)
{
    float4 clip = mul(UNITY_MATRIX_P, float4(0.0, 0.0, -max(forward, _ProjectionParams.y * 1.01), 1.0));
    float depth = clip.z / clip.w;
    #if UNITY_REVERSED_Z
        return max(depth, 1e-6);
    #else
        return min(depth * 0.5 + 0.5, 0.999999);
    #endif
}

// Granulado fino de 0 a 1, para um aviao entrar na nuvem aos poucos em vez de ser cortado em fatias.
float CloudGrain(float2 pixel) { return frac(52.9829189 * frac(dot(pixel, float2(0.06711056, 0.00583715)))); }

half CloudHazeAmount(float distance, float2 range)
{
    return 1.0 - exp(-CloudHazeDepth((distance * _HazeColor.w - range.x) / range.y));
}

#endif
