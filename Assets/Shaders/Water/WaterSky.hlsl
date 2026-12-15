#ifndef FSIM_WATER_SKY_INCLUDED
#define FSIM_WATER_SKY_INCLUDED

// O ceu que aparece refletido no mar: as mesmas contas do Skybox.shadergraph, sem o disco do sol.
// As cores vem do material do ceu (WaterSurface.cs), entao mudar as cores la ja muda o reflexo.
// Se mudar as contas no grafico, mude aqui tambem.

float4 _SkyDayLow;
float4 _SkyDayHigh;
float4 _SkyNightLow;
float4 _SkyNightHigh;
float4 _SkySunset;
float4 _SkySunsetGlow;
float4 _SkyHeights; // xy altura das cores no ceu, zw altura do sol entre a noite e o dia
float4 _CloudCover; // cor da camada de nuvens vista de baixo; a = quanto ela fecha o ceu (CloudField.cs)

// O que e igual no ceu inteiro neste instante. low = rente ao horizonte, high = la no alto.
void WaterSkyBase(out half3 low, out half3 high)
{
    float day = smoothstep(_SkyHeights.z, _SkyHeights.w, _MainLightPosition.y);
    low = lerp(_SkyNightLow.rgb, _SkyDayLow.rgb, day);
    high = lerp(_SkyNightHigh.rgb, _SkyDayHigh.rgb, day);
}

half3 WaterSky(float3 direction, float3 sun, half3 low, half3 high)
{
    half3 color = lerp(low, high, smoothstep(_SkyHeights.x, _SkyHeights.y, direction.y));

    float nearHorizon = 1.0 - abs(direction.y);
    float sunset = saturate(dot(sun, direction)) * smoothstep(0.3, 0.0, abs(sun.y)) * smoothstep(0.6, 1.0, nearHorizon);
    color = lerp(color, _SkySunset.rgb, sunset);
    color += _SkySunsetGlow.rgb * (sunset * smoothstep(0.68, 1.5, nearHorizon) * smoothstep(0.3, 0.1, sun.y));

    return lerp(color, _CloudCover.rgb, _CloudCover.a);
}

#endif
