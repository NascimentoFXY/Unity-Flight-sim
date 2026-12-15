Shader "FSIM/Cloud Deck"
{
    // Nuvens volumetricas que fecham o ceu.
    // Passe 1 (CloudMarch): percorre o volume em uma textura pequena. E o unico passe caro, e roda em poucos pixels.
    // Passe 2 (CloudBlur): apaga o granulado do passe 1, ainda na textura pequena.
    // Passe 3 (CloudMap): desenha as nuvens achatadas no mapa que substitui o volume ao longe (CloudFarMap.cs).
    // Passe 0 (CloudDeck): mostra essa textura, cada pixel com a profundidade da nuvem que aparece nele. Assim montanhas e avioes
    // ficam na frente ou atras pelo teste de profundidade normal, sem precisar da Depth Texture.
    // Com a camera perto da camada a nuvem e dividida em fatias: um aviao some aos poucos ao entrar nela.
    Properties
    {
        [NoScaleOffset] _VolumeNoise ("Ruido 3D", 3D) = "gray" {}
        _Color ("Cor", Color) = (1, 1, 1, 1)
        _NoiseTile ("Tamanho das formas (m)", Float) = 4700
        _SecondTile ("Tamanho das formas maiores (m)", Float) = 7900
        _DetailTile ("Tamanho do detalhe (m)", Float) = 1370
        _DetailStrength ("Forca do detalhe", Range(0, 1)) = 0.45
        _Extinction ("Densidade", Range(0.002, 0.04)) = 0.014
        _SunStrength ("Sol", Range(0, 2)) = 0.75
        _AmbientStrength ("Ambiente", Range(0, 2)) = 0.85
        _BelowBrightness ("Claridade vista de baixo", Range(0, 2)) = 1
        _BelowContrast ("Contraste visto de baixo", Range(0, 1)) = 0.6
    }

    HLSLINCLUDE
    #pragma target 3.5
    #include "CloudLighting.hlsl"

    TEXTURE3D(_VolumeNoise); SAMPLER(sampler_VolumeNoise);
    TEXTURE2D(_VolumeResult); SAMPLER(sampler_VolumeResult);
    TEXTURE2D(_VolumeDepth);  SAMPLER(sampler_VolumeDepth);
    TEXTURE2D(_Weather);      SAMPLER(sampler_Weather); // rgb deslocamento do ruido (m), a zona cheia (1) ou vazia (-1)
    TEXTURE2D(_FarMap);       SAMPLER(sampler_FarMap);  // ruido das nuvens em quatro alturas, de baixo para cima

    CBUFFER_START(UnityPerMaterial)
        half4 _Color;
        float _NoiseTile;
        float _SecondTile;
        float _DetailTile;
        half _DetailStrength;
        float _Extinction;
        half _SunStrength;
        half _AmbientStrength;
        half _BelowBrightness;
        half _BelowContrast;
        // Preenchidos pelo CloudVolume.cs a cada camera:
        float4x4 _ShapeSpace;    // de metros (a partir da camera) para cada ruido: giro, tamanho e deslocamento
        float4x4 _SecondSpace;
        float4x4 _DetailSpace;
        float4 _WeatherSpace;    // xy posicao da camera no mapa do tempo, z = 1 / tamanho do mapa, w = forca das clareiras
        float4 _Slab;            // x altura da camera sobre a base, y espessura, z passos
        float4 _RayRight;        // ja multiplicados pela abertura da camera
        float4 _RayUp;
        float4 _RayForward;
        float4 _VolumeSunDir;
        float4 _VolumeSunColor;
        float4 _VolumeAmbient;
        float4 _VolumeBelow;     // luz difusa de baixo; w = quanto o horizonte esta fechado
        float4 _VolumeTexel;
        float _DeckHeight;       // altitude, no mundo, da face virada para a camera
        half _DeckAmount;
        half _DeckInside;
        half _DeckSlices;        // 1 ou 3
        float _FarStart;         // distancia em que o mapa plano entra no lugar do volume
        float4 _ResolutionLevel; // x tamanho de textura que esta sendo desenhado (0 = 100%, 3 = 12,5%), y = 1 se ele cobre a tela toda
        float _SingleLevel;      // 1 = o grafico e reto: um so tamanho, sem conta por pixel
        float4 _MapRect;         // pedaco do mapa a desenhar: canto e tamanho
        float4 _MapWindow;       // xy canto do mapa a partir da camera (m), zw o mesmo canto na textura
    CBUFFER_END

    float _ResolutionCurve[32]; // o grafico do CloudSettings, ja convertido em tamanhos de textura
    #define RESOLUTION_REACH 100000.0 // igual ao CloudResolution.cs

    // Cor e, para os tufos saberem o que esta na frente, distancia e opacidade.
    struct VolumeOutput
    {
        half4 color : SV_Target0;
        half2 depth : SV_Target1; // x distancia codificada * opacidade, y opacidade
    };

    #define MAP_SIZE 2048.0 // igual ao CloudFarMap.cs
    #define HAZE_END 3.5 // daqui em diante DECK_HAZE ja cobre tudo, em multiplos da distancia da neblina
    #define DECK_HAZE float2(0.9, 1.2) // so clareia bem longe: a camada segue visivel ate quase tocar o horizonte

    struct ScreenVaryings
    {
        float4 positionCS : SV_POSITION;
        float2 screen     : TEXCOORD0; // -1 a 1, com +1 em cima
    };

    // Um triangulo que cobre a textura inteira.
    ScreenVaryings ScreenVert(uint id : SV_VertexID)
    {
        ScreenVaryings o;
        o.screen = float2((id << 1) & 2, id & 2) * 2.0 - 1.0;
        o.positionCS = float4(o.screen, 0.5, 1.0);
        #if UNITY_UV_STARTS_AT_TOP
            o.screen.y = -o.screen.y;
        #endif
        return o;
    }

    // Tamanho de textura que o grafico pede na direcao do olhar. slope = altura / distancia horizontal do raio.
    float ResolutionLevel(float slope)
    {
        slope = abs(slope) < 1e-4 ? (slope < 0.0 ? -1e-4 : 1e-4) : slope;
        float a = -_Slab.x / slope, b = (_Slab.y - _Slab.x) / slope;
        float near = max(min(a, b), 0.0), far = max(a, b);
        // Um pouco depois da face mais proxima: dentro da camada ainda separa o que esta perto do que esta longe.
        float distance = (near + 0.25 * max(far - near, 0.0)) * sqrt(1.0 + slope * slope);
        float at = sqrt(saturate(distance / RESOLUTION_REACH)) * 31.0;
        int i = min((int)at, 30);
        return lerp(_ResolutionCurve[i], _ResolutionCurve[i + 1], at - i);
    }

    half Sample3D(float4x4 space, float3 p, float lod)
    {
        return SAMPLE_TEXTURE3D_LOD(_VolumeNoise, sampler_VolumeNoise, mul(space, float4(p, 1.0)).xyz, max(lod, 0.0)).r;
    }

    // Dois tamanhos sem relacao, girados para lados diferentes. Somar achata o contraste; o 1.3 devolve.
    half Shape(float3 p, float lod)
    {
        half a = Sample3D(_ShapeSpace, p, lod);
        half b = Sample3D(_SecondSpace, p, lod - 0.75);
        return (a * 0.5h + b * 0.5h - 0.5h) * 1.3h + 0.5h;
    }
    ENDHLSL

    SubShader
    {
        // 3005: depois da agua (3000) e antes dos tufos (3010).
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+5" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "CloudDeck"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            // O resultado em cada tamanho. Todos usam o mesmo sampler.
            TEXTURE2D(_Result0); TEXTURE2D(_Result1); TEXTURE2D(_Result2); TEXTURE2D(_Result3);
            TEXTURE2D(_Depth0);  TEXTURE2D(_Depth1);  TEXTURE2D(_Depth2);  TEXTURE2D(_Depth3);
            SAMPLER(sampler_Result0); SAMPLER(sampler_Depth0);
            float4 _LevelTexels[4];

            void ReadLevel(int level, half weight, float2 uv, inout half4 cloud, inout half2 seen)
            {
                if (weight <= 0.0h) return;
                uv -= _LevelTexels[level].xy * 0.5;
                if (level == 0)      { cloud += weight * SAMPLE_TEXTURE2D_LOD(_Result0, sampler_Result0, uv, 0); seen += weight * SAMPLE_TEXTURE2D_LOD(_Depth0, sampler_Depth0, uv, 0).rg; }
                else if (level == 1) { cloud += weight * SAMPLE_TEXTURE2D_LOD(_Result1, sampler_Result0, uv, 0); seen += weight * SAMPLE_TEXTURE2D_LOD(_Depth1, sampler_Depth0, uv, 0).rg; }
                else if (level == 2) { cloud += weight * SAMPLE_TEXTURE2D_LOD(_Result2, sampler_Result0, uv, 0); seen += weight * SAMPLE_TEXTURE2D_LOD(_Depth2, sampler_Depth0, uv, 0).rg; }
                else                 { cloud += weight * SAMPLE_TEXTURE2D_LOD(_Result3, sampler_Result0, uv, 0); seen += weight * SAMPLE_TEXTURE2D_LOD(_Depth3, sampler_Depth0, uv, 0).rg; }
            }

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 ray        : TEXCOORD0;
                half slice        : TEXCOORD1; // 0 = a mais proxima
            };

            // slice.x: 0 a 2, da mais proxima para a mais distante.
            Varyings Vert(float3 ring : POSITION, float2 slice : TEXCOORD0)
            {
                Varyings o;
                o.slice = slice.x;
                if (_DeckInside > 0.5)
                {
                    // Dentro da camada: cobre a tela.
                    float2 screen = ring.xz / max(length(ring.xz), 1.0) * 3.0;
                    o.ray = (_RayForward.xyz + _RayRight.xyz * screen.x + _RayUp.xyz * screen.y) * 80.0;
                }
                else
                {
                    float height = _DeckHeight - GetCameraPositionWS().y;
                    o.ray = float3(ring.x, ring.y * height, ring.z); // o ultimo anel (y = 0) fecha o horizonte
                }
                o.positionCS = TransformWorldToHClip(GetCameraPositionWS() + o.ray);

                o.positionCS.z = o.positionCS.w * 0.5; // a profundidade de verdade sai no Frag
                if (slice.x >= _DeckSlices) o.positionCS = float4(0.0, 0.0, 0.0, 1.0); // fatia sem uso: nao desenha nada
                return o;
            }

            half4 Frag(Varyings i, out float outDepth : SV_Depth) : SV_Target
            {
                // Pela direcao do raio, e nao pela posicao do pixel: funciona com a imagem virada ou nao.
                float forward = dot(i.ray, _RayForward.xyz);
                float2 screen = float2(dot(i.ray, _RayRight.xyz) / dot(_RayRight.xyz, _RayRight.xyz),
                                       dot(i.ray, _RayUp.xyz) / dot(_RayUp.xyz, _RayUp.xyz)) / forward;
                float2 uv = screen * 0.5 + 0.5;

                half4 cloud = 0.0h;
                half2 seen = 0.0h;
                if (_SingleLevel > 0.5)
                {
                    uv -= _VolumeTexel.xy * 0.5;
                    seen = SAMPLE_TEXTURE2D_LOD(_VolumeDepth, sampler_VolumeDepth, uv, 0).rg;
                }
                else
                {
                    // Mistura os dois tamanhos mais proximos do que o grafico pede nesta distancia.
                    float level = ResolutionLevel(i.ray.y / max(length(i.ray.xz), 1e-4));
                    int finer = (int)level;
                    ReadLevel(finer, finer + 1.0 - level, uv, cloud, seen);
                    ReadLevel(min(finer + 1, 3), level - finer, uv, cloud, seen);
                }
                float distance = DecodeCloudDistance(seen.x / max(seen.y, 0.004h));

                // A media com o que esta atras nunca pode empurrar a nuvem para fora da camada: vista de cima, ela sumiria no mar.
                float slope = i.ray.y / length(i.ray);
                if (_Slab.x > 0.0 && slope < -1e-4) distance = min(distance, _Slab.x / -slope * 0.98);

                // Nuvem distante: basta a primeira fatia, com a imagem inteira.
                bool sliced = _DeckSlices > 1.5h && distance < 1500.0;
                if (seen.y < 0.003h || (!sliced && i.slice > 0.5h)) discard;
                if (_SingleLevel > 0.5) cloud = SAMPLE_TEXTURE2D_LOD(_VolumeResult, sampler_VolumeResult, uv, 0);

                if (sliced)
                {
                    // A nuvem fecha aos poucos a partir da borda. Cada fatia cobre a mesma fracao do que sobrou;
                    // a ultima completa o resto, e a soma e sempre igual a imagem inteira.
                    float depth = min(distance, 150.0);
                    half each = 1.0h - pow(1.0h - min(cloud.a, 0.94h), 1.0h / 3.0h);
                    half part = i.slice < 1.5h ? each : 1.0h - (1.0h - cloud.a) / ((1.0h - each) * (1.0h - each));
                    distance += depth * ((i.slice + CloudGrain(i.positionCS.xy)) * 0.9 - 0.9);
                    cloud *= part / max(cloud.a, 0.003h);
                }
                // A imagem pode ter sido calculada alguns quadros atras, com a camera virada para outro lado (CloudHistory.cs).
                outDepth = CloudDeviceDepth(distance * dot(i.ray, -UNITY_MATRIX_V[2].xyz) / length(i.ray));
                return cloud;
            }
            ENDHLSL
        }

        Pass
        {
            Name "CloudMarch"
            Tags { "LightMode" = "CloudMarch" }
            Blend Off
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma vertex ScreenVert
            #pragma fragment Frag

            // Nuvem distante: uma leitura do mapa plano no lugar das tres do ruido 3D.
            half SampleMap(float2 uv, float h, float lod)
            {
                half4 layers = SAMPLE_TEXTURE2D_LOD(_FarMap, sampler_FarMap, uv, lod);
                return dot(layers, saturate(1.0 - abs(clamp(h * 4.0 - 0.5, 0.0, 3.0) - float4(0.0, 1.0, 2.0, 3.0))));
            }

            // O centro da camada e sempre cheio; o ruido come as faces, e por isso surgem bolsoes em baixo e domos em cima.
            half ToDensity(half noise, float h, half bias)
            {
                half body = saturate(h / 0.34) * saturate((1.0 - h) / 0.6);
                return saturate((body * 1.4h - 1.4h + (noise - 0.5h) * 1.3h + bias) * 2.5h);
            }

            static const half Bayer[16] = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };

            VolumeOutput Frag(ScreenVaryings i)
            {
                VolumeOutput o = (VolumeOutput)0;
                float3 dir = normalize(_RayForward.xyz + _RayRight.xyz * i.screen.x + _RayUp.xyz * i.screen.y);
                if (_ResolutionLevel.y < 0.5)
                {
                    // Este tamanho so e calculado onde o grafico o usa, com uma folga para o borrao do passe 2.
                    float slope = dir.y / max(length(dir.xz), 1e-4);
                    float margin = _VolumeTexel.y * 10.0 * length(_RayUp.xyz) * (1.0 + slope * slope);
                    float3 wanted = float3(ResolutionLevel(slope - margin), ResolutionLevel(slope), ResolutionLevel(slope + margin));
                    float low = min(wanted.x, min(wanted.y, wanted.z)), high = max(wanted.x, max(wanted.y, wanted.z));
                    if (high <= _ResolutionLevel.x - 1.0 || low >= _ResolutionLevel.x + 1.0) return o;
                }
                float base = _Slab.x, thickness = _Slab.y;
                // A luz difusa passa da que se ve de baixo para a que se ve de cima enquanto a camera atravessa a camada, nunca de uma vez.
                half fromAbove = smoothstep(0.0, 1.0, base / thickness);

                // Trecho do raio dentro da camada.
                float dirY = abs(dir.y) < 1e-4 ? (dir.y < 0.0 ? -1e-4 : 1e-4) : dir.y;
                float tBase = -base / dirY, tTop = (thickness - base) / dirY;
                float near = max(min(tBase, tTop), 0.0), far = max(tBase, tTop);

                float flat = length(dir.xz);
                half horizon = smoothstep(0.85h, 0.99h, CloudHazeAmount(near * flat, DECK_HAZE) * CloudHazeBand(dir));
                if (far <= 0.0) return o;
                half4 hazeResult = half4(CloudHazeColor(dir), 1.0h) * _VolumeBelow.w;
                if (horizon >= 1.0h)
                {
                    o.color = hazeResult;
                    o.depth = half2(EncodeCloudDistance(near), 1.0) * hazeResult.a;
                    return o;
                }

                // Quase deitado na camada o raio anda ate a neblina se fechar. Os passos crescem com a distancia:
                // curtos perto da camera, onde a distancia da nuvem precisa sair certa, e longos la no fundo.
                float closeUp = saturate(1.0 - near / 1500.0);
                float usual = 5500.0 + near * 0.5;
                float span = min(far, max(near + usual, HAZE_END / max(_HazeColor.w, 1e-5))) - near;
                float growth = log(1.0 + span / lerp(usual, 500.0, closeUp));
                float growthScale = 1.0 / (exp(growth) - 1.0);
                // Ao longe o volume aparece achatado: bastam menos passos.
                float wanted = lerp(_Slab.z, max(_Slab.z * 0.6, 5.0), smoothstep(0.8, 1.2, near / _FarStart));
                int steps = (int)min(wanted * (1.0 + 0.45 * max(growth - 1.5, 0.0)), 48.0);

                // Longe, o detalhe diminui aos poucos ate virar uma massa continua, em vez de a camada acabar.
                float lodScale = _VolumeTexel.y * 2.0 * length(_RayUp.xyz) * sqrt(1.0 / max(abs(dir.y), 0.004)) * 64.0 / _NoiseTile; // pixels do ruido por pixel da tela
                float detailLod = log2(_NoiseTile / _DetailTile);
                uint2 cell = (uint2)i.positionCS.xy & 3;
                half jitter = (Bayer[cell.y * 4 + cell.x] + 0.5h) / 16.0h;

                // A troca entre volume e mapa e pontilhada em uma faixa; o passe 2 mistura os pontos.
                float farStart = _FarStart * (0.85 + 0.3 * frac(jitter * 7.0));
                float mapLod = log2(_NoiseTile / 64.0 * _WeatherSpace.z * MAP_SIZE);

                half fullest = lerp(0.55h, 0.8h, smoothstep(0.85h, 1.0h, _DeckAmount));
                half cover = lerp(-1.0h, 1.05h, _DeckAmount) - 1.3h * saturate(1.0h - _DeckAmount * 5.0h); // surge aos poucos, do nada

                float3 sunDir = _VolumeSunDir.xyz;
                half facing = saturate(dot(dir, sunDir));
                half glow = facing * facing; glow *= glow; glow *= glow;
                // Quem esta embaixo ve o lado da sombra: so uma parte do sol atravessa a nuvem.
                half3 sun = _VolumeSunColor.rgb * (_SunStrength * (1.0h + glow * 0.8h) * lerp(0.45h, 1.0h, fromAbove));
                half visibility = 1.0h;
                half3 light = 0;
                half cityReach = 0.0h; // quanto do clarao das cidades chega ao que aparece neste pixel
                float seenAt = 0.0; // distancia media do que aparece neste pixel

                for (int s = 0; s < steps; s++)
                {
                    float grown = exp(growth * (s + jitter) / steps);
                    float t = near + span * (grown - 1.0) * growthScale;
                    float stepLength = span * growthScale * grown * growth / steps;
                    float3 p = dir * t;
                    float h = (base + p.y) / thickness;
                    float lod = log2(max(t * lodScale, 1.0));

                    // O mapa do tempo nao se repete: diz onde ha clareiras e entorta o ruido 3D, que assim tambem deixa de se repetir.
                    float2 weatherUV = _WeatherSpace.xy + p.xz * _WeatherSpace.z;
                    float4 weather = SAMPLE_TEXTURE2D_LOD(_Weather, sampler_Weather, weatherUV, 0);
                    float3 warped = p + weather.xyz;
                    half bias = min(cover + weather.w * _WeatherSpace.w, fullest); // o limite mantem o relevo mesmo onde esta tudo cheio
                    bool isFar = t > farStart;
                    half density;
                    if (isFar) density = ToDensity(SampleMap(weatherUV, h, lod + mapLod), h, bias);
                    else
                    {
                        half noise = Shape(warped, lod);

                        // Detalhe so onde pode mudar o resultado: economiza leituras no ceu vazio.
                        density = ToDensity(noise + 0.2h, h, bias);
                        if (density > 0.0h)
                        {
                            half detail = Sample3D(_DetailSpace, warped, lod + detailLod);
                            density = ToDensity(lerp(noise, detail, _DetailStrength), h, bias);
                        }
                    }

                    if (density > 0.01h)
                    {
                        // Uma unica leitura na direcao do sol da o volume; o resto da camada acima entra como media.
                        float3 q = p + sunDir * 260.0;
                        float qh = (base + q.y) / thickness;
                        half above = isFar ? SampleMap(weatherUV + sunDir.xz * (260.0 * _WeatherSpace.z), qh, lod + mapLod)
                                           : Sample3D(_ShapeSpace, q + weather.xyz, lod + 1.0);
                        half blocker = ToDensity(above, qh, bias);
                        half overhead = saturate(1.0 - h) * (0.4h + 0.6h * _DeckAmount);
                        half direct = exp(-blocker * 1.6h - overhead * 2.6h);

                        // Vista de baixo, a saliencia mais pendurada e a mais escura; as reentrancias deixam passar luz.
                        half thin = lerp(1.0h - _BelowContrast * 0.75h, 1.0h + _BelowContrast * 0.5h, saturate((h - 0.04) / 0.3));
                        half3 diffuse = lerp(_VolumeBelow.rgb * (_BelowBrightness * thin),
                                             _VolumeAmbient.rgb * (_AmbientStrength * (0.65h + 0.35h * saturate(h))), fromAbove);

                        half absorbed = 1.0h - exp(-density * _Extinction * stepLength);
                        light += (sun * direct + diffuse) * (absorbed * visibility);
                        cityReach += (0.15h + 0.85h * exp(-saturate(h) * 3.0h)) * (absorbed * visibility); // vem de baixo: a base acende mais
                        seenAt += t * (absorbed * visibility);
                        visibility *= 1.0h - absorbed;
                        if (visibility < 0.02h) { visibility = 0.0h; break; }
                    }
                }

                // Raio quase deitado dentro da camada: o que passou do alcance dos passos tambem e nuvem.
                half beyond = saturate((far - near - span) / span) * visibility;

                half alpha = 1.0h - visibility;
                seenAt = alpha > 0.001h ? seenAt / alpha : near;
                light += CloudCityGlow(dir.xz * seenAt) * cityReach;
                half3 color = CloudSoftClip(light / max(alpha, 0.001h) * _Color.rgb);
                half haze = CloudHazeAmount(seenAt * flat, DECK_HAZE) * CloudHazeBand(dir);
                color = lerp(color, CloudHazeColor(dir), haze) * alpha;
                o.color = lerp(half4(color, alpha) + hazeResult * beyond, hazeResult, horizon);
                // O fundo branco do horizonte fica longe, atras de tudo o que os passos encontraram.
                half behind = beyond * _VolumeBelow.w;
                seenAt = lerp(seenAt, near + span * 1.5, behind / max(alpha + behind, 0.001h));
                o.depth = half2(EncodeCloudDistance(seenAt), 1.0) * o.color.a;
                return o;
            }
            ENDHLSL
        }

        Pass
        {
            Name "CloudBlur"
            Tags { "LightMode" = "CloudBlur" }
            Blend Off
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma vertex ScreenVert
            #pragma fragment Frag

            VolumeOutput Frag(ScreenVaryings i)
            {
                // Centrado no canto do pixel, quatro leituras fazem a media exata de 4x4: o padrao do passe 1 some por completo.
                // Esse meio pixel de deslocamento e devolvido no passe 0.
                float2 uv = i.screen * 0.5 + 0.5 + _VolumeTexel.xy * 0.5;
                float2 d = _VolumeTexel.xy;
                half4 c = SAMPLE_TEXTURE2D_LOD(_VolumeResult, sampler_VolumeResult, uv + float2(-d.x, -d.y), 0)
                        + SAMPLE_TEXTURE2D_LOD(_VolumeResult, sampler_VolumeResult, uv + float2( d.x, -d.y), 0)
                        + SAMPLE_TEXTURE2D_LOD(_VolumeResult, sampler_VolumeResult, uv + float2(-d.x,  d.y), 0)
                        + SAMPLE_TEXTURE2D_LOD(_VolumeResult, sampler_VolumeResult, uv + float2( d.x,  d.y), 0);
                half2 z = SAMPLE_TEXTURE2D_LOD(_VolumeDepth, sampler_VolumeDepth, uv + float2(-d.x, -d.y), 0).rg
                        + SAMPLE_TEXTURE2D_LOD(_VolumeDepth, sampler_VolumeDepth, uv + float2( d.x, -d.y), 0).rg
                        + SAMPLE_TEXTURE2D_LOD(_VolumeDepth, sampler_VolumeDepth, uv + float2(-d.x,  d.y), 0).rg
                        + SAMPLE_TEXTURE2D_LOD(_VolumeDepth, sampler_VolumeDepth, uv + float2( d.x,  d.y), 0).rg;
                VolumeOutput o;
                o.color = c * 0.25h;
                o.depth = z * 0.25h;
                return o;
            }
            ENDHLSL
        }

        Pass
        {
            Name "CloudMap"
            Tags { "LightMode" = "CloudMap" }
            Blend Off
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            struct MapVaryings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
            };

            MapVaryings Vert(uint id : SV_VertexID)
            {
                MapVaryings o;
                float2 corner = float2(id == 1 || id == 2 || id == 4, id == 2 || id == 4 || id == 5);
                o.uv = _MapRect.xy + corner * _MapRect.zw;
                o.positionCS = float4(o.uv * 2.0 - 1.0, 0.5, 1.0);
                #if UNITY_UV_STARTS_AT_TOP
                    o.positionCS.y = -o.positionCS.y;
                #endif
                return o;
            }

            // Ruido na altura do meio de um dos quatro andares.
            half Layer(float3 p, float floor, float lod, float detailLod)
            {
                p.y += (floor + 0.5) * 0.25 * _Slab.y - _Slab.x;
                return lerp(Shape(p, lod), Sample3D(_DetailSpace, p, detailLod), _DetailStrength);
            }

            half4 Frag(MapVaryings i) : SV_Target
            {
                float2 ground = _MapWindow.xy + frac(i.uv - _MapWindow.zw) / _WeatherSpace.z;
                float3 p = float3(ground.x, 0.0, ground.y) + SAMPLE_TEXTURE2D_LOD(_Weather, sampler_Weather, i.uv, 0).xyz;
                float lod = log2(64.0 / (_WeatherSpace.z * MAP_SIZE * _NoiseTile));
                float detailLod = lod + log2(_NoiseTile / _DetailTile);

                return half4(Layer(p, 0.0, lod, detailLod), Layer(p, 1.0, lod, detailLod), Layer(p, 2.0, lod, detailLod), Layer(p, 3.0, lod, detailLod));
            }
            ENDHLSL
        }
    }
}
