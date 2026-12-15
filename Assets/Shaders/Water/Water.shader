Shader "FSIM/Water"
{
    // O mar. A malha (WaterSurface.cs) tem poucos triangulos e fica sempre em volta da camera; ondas, cores e espuma sao feitas aqui,
    // presas a posicao real no mundo. Para mudar a aparencia, mexa no material Agua.mat.
    // Para nao tremer ao longe, cada onda some antes de ficar menor que um pixel, e o que ela faria com a luz vira brilho espalhado.
    Properties
    {
        [Header(Cores)]
        _Deep ("Mar aberto", Color) = (0.11, 0.29, 0.40, 1)
        _Coast ("Perto da costa", Color) = (0.15, 0.45, 0.51, 1)
        _Shallow ("Beira da praia", Color) = (0.35, 0.68, 0.66, 1)
        _Foam ("Espuma", Color) = (0.93, 0.95, 0.96, 1)

        [Header(Costa)]
        _ShallowWidth ("Largura da beira, em metros", Range(5, 300)) = 110
        _CoastWidth ("Onde comeca o mar aberto, em metros", Range(50, 480)) = 420
        _FoamWidth ("Largura da espuma, em metros", Range(0, 60)) = 16

        [Header(Ondas e vento)]
        _Waves ("Altura das ondas", Range(0, 2)) = 1
        _Gusts ("Manchas de vento", Range(0, 2)) = 1
        _Crests ("Espuma nas ondas", Range(0, 1)) = 0.5
        _Speed ("Velocidade", Range(0, 3)) = 1
        _SunGlint ("Brilho do sol", Range(0, 2)) = 1

        [Header(Distancia)]
        _HazeDistance ("Onde o mar se funde ao ceu, em metros", Float) = 60000

        [Header(Mapa da costa)]
        [NoScaleOffset] _ShoreMap ("Mapa (menu FSIM, Agua)", 2D) = "white" {}
        _ShoreArea ("Canto x, canto z, lado", Vector) = (0, 0, 50000, 0)
    }

    HLSLINCLUDE
    #pragma target 3.0
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

    CBUFFER_START(UnityPerMaterial)
        half4 _Deep;
        half4 _Coast;
        half4 _Shallow;
        half4 _Foam;
        float4 _ShoreArea;
        float _ShallowWidth;
        float _CoastWidth;
        float _FoamWidth;
        float _Waves;
        float _Gusts;
        float _Crests;
        float _Speed;
        float _SunGlint;
        float _HazeDistance;
    CBUFFER_END

    // O ceu fica a esta "distancia" na conta de profundidade (1 = colado na camera) e cobre tudo o que passar dela.
    #define SEA_DEPTH 9e-7

    // Distancia deste vertice ate a camera, em metros. vertex: xz direcao, y numero do anel (WaterMesh.cs).
    // O mar e plano: os aneis so existem para a conta nao perder precisao e para o mar chegar ate o horizonte sem sumir atras do ceu.
    float2 SeaOffset(float3 vertex)
    {
        if (vertex.y < 1.5) return vertex.xz * 2500.0;
        if (vertex.y > 2.5) return vertex.xz * 2e7; // a borda coincide com a linha do horizonte mesmo a 12 km de altitude

        // O segundo anel para na linha em que o ceu comecaria a cobrir: uma reta, a esta distancia a frente da camera.
        float ahead = 0.99 / (SEA_DEPTH / _ProjectionParams.y + 1.0 / _ProjectionParams.z);
        float3 forward = -GetViewToWorldMatrix()._m02_m12_m22;
        float below = forward.y * (GetObjectToWorldMatrix()._m13 - GetCameraPositionWS().y);
        float slope = dot(vertex.xz, forward.xz);
        return vertex.xz * clamp((ahead - below) / max(slope, 1e-3), 2600.0, ahead * 6.0);
    }

    float4 SeaPosition(float3 vertex)
    {
        float2 offset = SeaOffset(vertex);
        float3 camera = GetCameraPositionWS();
        float4 positionCS = TransformWorldToHClip(float3(camera.x + offset.x, GetObjectToWorldMatrix()._m13, camera.z + offset.y));
        // Ate o segundo anel a profundidade e a verdadeira. Dali ao ultimo, fica logo a frente do ceu.
        if (vertex.y > 2.5)
        {
            #if UNITY_REVERSED_Z
                positionCS.z = positionCS.w * SEA_DEPTH;
            #else
                positionCS.z = positionCS.w * (1.0 - 2.0 * SEA_DEPTH);
            #endif
        }
        return positionCS;
    }
    ENDHLSL

    SubShader
    {
        // Depois do terreno e antes do ceu: nem o mar atras das ilhas nem o ceu atras do mar sao calculados.
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+50" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Cull Off

        Pass
        {
            Name "Water"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fragment _ FSIM_WATER_RICH
            #include "WaterSky.hlsl"

            TEXTURE2D(_WaterNoise); SAMPLER(sampler_WaterNoise); // rg inclinacao, b altura (SimpleNoise.cs)
            TEXTURE2D(_ShoreMap);   SAMPLER(sampler_ShoreMap);

            #define NOISE_CELLS 128.0  // igual ao SimpleNoise.cs
            #define SHORE_RANGE 640.0  // iguais ao ShoreMapBaker.cs
            #define SHORE_LAND 128.0

            // Tamanho de cada onda, em metros, e quanto ela esta girada (cosseno, seno), para o desenho nao se repetir.
            #define SMALL_SIZE 5.0
            #define MEDIUM_SIZE 17.0
            #define LARGE_SIZE 70.0
            #define PATCH_SIZE 700.0
            #define GUST_SIZE 2600.0
            #define SMALL_TURN float2(0.955, 0.296)
            #define MEDIUM_TURN float2(0.454, 0.891)
            #define LARGE_TURN float2(-0.505, 0.863)
            #define PATCH_TURN float2(0.267, 0.964)
            #define GUST_TURN float2(0.921, 0.389)

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 waves      : TEXCOORD0; // xy pequena, zw media
                float4 winds      : TEXCOORD1; // xy rajadas, zw manchas
                float4 places     : TEXCOORD2; // xy onda grande, zw mapa da costa
                float3 toCamera   : TEXCOORD3;
                half3 ambient     : TEXCOORD4;
                half3 skyLow      : TEXCOORD5;
                half3 skyHigh     : TEXCOORD6;
            };

            float2 Turn(float2 p, float2 turn) { return float2(p.x * turn.x - p.y * turn.y, p.x * turn.y + p.y * turn.x); }
            half2 TurnBack(half2 p, float2 turn) { return half2(p.x * turn.x + p.y * turn.y, p.y * turn.x - p.x * turn.y); }

            // A parte inteira da posicao da camera sai da conta: sobra precisao mesmo a 100 km do inicio do mapa.
            float2 NoiseUV(float2 camera, float2 offset, float2 drift, float size, float2 turn)
            {
                float scale = 1.0 / (size * NOISE_CELLS);
                return frac(Turn(camera + drift * _Time.y * _Speed, turn) * scale) + Turn(offset, turn) * scale;
            }

            Varyings Vert(float3 vertex : POSITION)
            {
                Varyings o;
                o.positionCS = SeaPosition(vertex);

                float4x4 place = GetObjectToWorldMatrix();
                float3 camera = GetCameraPositionWS() - float3(place._m03, place._m13, place._m23); // posicao real: o salto da origem nao aparece
                float2 offset = SeaOffset(vertex);
                o.toCamera = float3(-offset.x, camera.y, -offset.y);

                o.waves.xy = NoiseUV(camera.xz, offset, float2(2.0, 0.6), SMALL_SIZE, SMALL_TURN);
                o.waves.zw = NoiseUV(camera.xz, offset, float2(-0.7, -3.0), MEDIUM_SIZE, MEDIUM_TURN);
                o.winds.xy = NoiseUV(camera.xz, offset, float2(5.0, 3.0), GUST_SIZE, GUST_TURN);
                o.winds.zw = NoiseUV(camera.xz, offset, float2(-4.0, 2.0), PATCH_SIZE, PATCH_TURN);
                o.places.xy = NoiseUV(camera.xz, offset, float2(4.0, 4.0), LARGE_SIZE, LARGE_TURN);
                o.places.zw = (camera.xz + offset - _ShoreArea.xy) / _ShoreArea.z;

                o.ambient = SampleSH(float3(0.0, 1.0, 0.0));
                WaterSkyBase(o.skyLow, o.skyHigh);
                return o;
            }

            half3 Noise(float2 uv) { return SAMPLE_TEXTURE2D(_WaterNoise, sampler_WaterNoise, uv).rgb; }
            half2 Slope(half3 noise, float2 turn) { return TurnBack(noise.rg * 2.0h - 1.0h, turn); }

            half4 Frag(Varyings i) : SV_Target
            {
                float reach = length(i.toCamera);
                float3 view = i.toCamera / reach;
                view.y = abs(view.y);
                // Quantos metros de mar cabem em um pixel, na direcao em que ele fica mais esticado.
                float pixel = reach * 2.0 / (abs(UNITY_MATRIX_P._m11) * _ScaledScreenParams.y * max(view.y, 0.002));

                half patches = Noise(i.winds.zw).b;
                half gust = smoothstep(0.36h, 0.64h, Noise(i.winds.xy).b * 0.6h + patches * 0.4h);
                half calm = (0.5h - gust) * _Gusts;

                // Cada onda some antes de caber em um pixel.
                float3 fade = saturate(1.5 - pixel / (0.5 * float3(SMALL_SIZE, MEDIUM_SIZE, LARGE_SIZE)));
                half3 ripple = Noise(i.waves.xy);
                half3 wave = Noise(i.waves.zw);
                half2 slope = Slope(ripple, SMALL_TURN) * (0.30 * fade.x) + Slope(wave, MEDIUM_TURN) * (0.26 * fade.y);
                #if defined(FSIM_WATER_RICH)
                    slope += Slope(Noise(i.places.xy), LARGE_TURN) * (0.16 * fade.z);
                #endif
                slope *= (0.9h - 0.7h * calm) * _Waves;
                float3 normal = normalize(float3(-slope.x, 1.0, -slope.y));
                float rough = 0.0167 * max(1.0 - 1.24 * calm, 0.2) * lerp(1.0, 0.4, fade.x) * max(_Waves, 0.1);

                // Cor da agua: clara na beira, escura no mar aberto.
                float shore = SAMPLE_TEXTURE2D(_ShoreMap, sampler_ShoreMap, i.places.zw).r * (SHORE_RANGE + SHORE_LAND) - SHORE_LAND;
                float uneven = shore + (patches - 0.5) * 90.0 * saturate(shore / 60.0);
                half3 body = lerp(_Shallow.rgb, _Coast.rgb, smoothstep(_ShallowWidth * 0.08, _ShallowWidth, uneven));
                body = lerp(body, _Deep.rgb, smoothstep(_ShallowWidth * 0.8, _CoastWidth, uneven));
                body *= 1.0h + calm * 0.34h;

                Light sun = GetMainLight();
                half3 light = sun.color * (saturate(sun.direction.y) * 0.55h) + i.ambient * 0.6h;

                // Reflexo do ceu. Ao longe ele vira a propria cor do horizonte: e o que esconde o fim do mar.
                float haze = 1.0 - exp(-pow(abs(reach / _HazeDistance), 1.5));
                float grazing = 1.0 - saturate(dot(normal, view));
                float grazing2 = grazing * grazing;
                float mirror = 0.02 + 0.98 * grazing2 * grazing2 * grazing / (1.0 + 9.0 * sqrt(rough));
                float3 bounce = reflect(-view, normal);
                bounce.y = lerp(abs(bounce.y) + sqrt(rough) * 0.5, 0.0, haze);
                half3 sky = WaterSky(normalize(bounce), sun.direction, i.skyLow, i.skyHigh);
                half3 color = lerp(body * light, sky, max(mirror, haze));

                // Brilho do sol.
                float3 between = normalize(view + sun.direction);
                float up = saturate(dot(between, normal));
                float up2 = max(up * up, 1e-3);
                float spread = exp((up2 - 1.0) / (up2 * rough)) / (rough * PI * up2 * up2);
                float rim = 1.0 - saturate(dot(between, view));
                float glint = min((0.02 + 0.98 * rim * rim * rim * rim * rim) * spread / (4.0 * max(view.y, 0.06)), 6.0);
                color += sun.color * (glint * 0.35 * _SunGlint * saturate(sun.direction.y * 20.0) * (1.0 - haze) * (1.0 - _CloudCover.a));

                // Espuma: na praia e, com vento, na crista das ondas. Some antes de ficar mais fina que um pixel.
                float edge = shore + ((ripple.b - 0.5) * fade.x + (wave.b - 0.5) * fade.y) * 24.0 + sin(_Time.y * 0.6 * _Speed + wave.b * 9.0) * 3.0;
                float foam = smoothstep(_FoamWidth * 1.6 + 0.01, _FoamWidth * 0.4, edge) * 0.75 * saturate(1.5 - pixel / (_FoamWidth * 1.5 + 0.01)) * step(0.5, _FoamWidth);
                #if defined(FSIM_WATER_RICH)
                    foam = max(foam, smoothstep(0.64, 0.74, (ripple.b + wave.b) * 0.5) * gust * fade.x * _Crests);
                #endif
                color = lerp(color, _Foam.rgb * light * 1.1h, foam);

                return half4(color, 1.0h);
            }
            ENDHLSL
        }

        // Profundidade antes das cores, quando a qualidade grafica pede.
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            float4 Vert(float3 vertex : POSITION) : SV_POSITION { return SeaPosition(vertex); }
            half Frag(float4 positionCS : SV_POSITION) : SV_Target { return positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            float4 Vert(float3 vertex : POSITION) : SV_POSITION { return SeaPosition(vertex); }
            half4 Frag() : SV_Target { return half4(0.0h, 1.0h, 0.0h, 0.0h); }
            ENDHLSL
        }
    }
}
