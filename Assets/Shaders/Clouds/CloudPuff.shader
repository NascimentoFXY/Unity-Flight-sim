Shader "FSIM/Cloud Puff"
{
    Properties
    {
        [NoScaleOffset] _PuffAtlas ("Atlas (RG luz lateral, B luz media, A alfa)", 2D) = "gray" {}
        [NoScaleOffset] _DetailNoise ("Ruido de detalhe", 2D) = "gray" {}
        [Toggle(_DETAIL)] _Detail ("Detalhe nas bordas (+1 leitura de textura)", Float) = 1
        _DetailScale ("Tamanho do detalhe (m)", Float) = 420
        _DetailStrength ("Forca do detalhe", Range(0, 1)) = 0.5
        _Color ("Cor", Color) = (1, 1, 1, 1)
        _SunStrength ("Sol", Range(0, 2)) = 0.6
        _AmbientStrength ("Ambiente", Range(0, 2)) = 0.8
        _Relief ("Relevo dos tufos", Range(0, 2)) = 1
        _ShadowSide ("Claridade do lado em sombra", Range(0, 1)) = 0.6
        _SilverLining ("Borda brilhante contra o sol", Range(0, 4)) = 1
    }

    SubShader
    {
        // 3010: depois da agua (transparente, 3000), senao ela apareceria por cima das nuvens vistas do alto.
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+10" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "CloudPuff"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local_fragment _DETAIL
            #include "CloudLighting.hlsl"

            TEXTURE2D(_PuffAtlas);   SAMPLER(sampler_PuffAtlas);
            TEXTURE2D(_DetailNoise); SAMPLER(sampler_DetailNoise);

            CBUFFER_START(UnityPerMaterial)
                float _DetailDistance;
                float4 _PuffSoft;   // x 1 / distancia em que a resolucao chega ao minimo, y quantas vezes ela cai pela metade
                half _DeckAmount;   // 0 = sem nuvens volumetricas
                half4 _Color;
                float _DetailScale;
                half _DetailStrength;
                half _SunStrength;
                half _AmbientStrength;
                half _Relief;
                half _ShadowSide;
                half _SilverLining;
            CBUFFER_END

            // Nuvens volumetricas na tela (ver CloudDeck.shader): o que delas esta na frente de um tufo o esconde.
            TEXTURE2D(_VolumeDepth); SAMPLER(sampler_VolumeDepth);
            float4 _RayRight;
            float4 _RayUp;
            float4 _RayForward;
            float4 _VolumeTexel;

            // Uma entrada por nuvem, calculada no CloudPlacement.cs.
            #define MAX_CLOUDS 448 // 14 KB: o GLES 3 garante 16. Igual ao CloudLayout.cs
            CBUFFER_START(CloudInstances)
                float4 _CloudPositions[MAX_CLOUDS];  // xyz mundo, w opacidade
                float4 _CloudTransforms[MAX_CLOUDS]; // x cos, y sen, z escala
            CBUFFER_END

            struct Attributes
            {
                float3 puffOffset : POSITION;
                float4 corner     : TEXCOORD0; // xy canto, z raio, w rotacao
                float4 cloud      : TEXCOORD1; // x indice da nuvem, y raio, z altura, w espessura da base
                float4 extra      : TEXCOORD2; // x variante, y principal, z achatamento, w escuridao
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 uv         : TEXCOORD0; // xy atlas, zw detalhe
                half4 light       : TEXCOORD1; // xy sol no plano do quad, z contraluz, w luz geral da nuvem
                half rim          : TEXCOORD4; // 1 no contorno da nuvem inteira
                float3 screen     : TEXCOORD5; // posicao na tela, dividir por z
                float3 depth      : TEXCOORD7; // x distancia, y maciez do encontro com as volumetricas, z 1 = resolucao minima
                half4 ambient     : TEXCOORD2; // w opacidade
                half4 haze        : TEXCOORD6; // rgb ja multiplicado por w
                half4 sun         : TEXCOORD3; // w altura em relacao a base
            };

            Varyings Vert(Attributes i)
            {
                Varyings o = (Varyings)0;
                float3 cam = GetCameraPositionWS();
                float4 cloudPos = _CloudPositions[(int)(i.cloud.x + 0.5)];
                float4 cloudXf = _CloudTransforms[(int)(i.cloud.x + 0.5)];
                float scale = cloudXf.z;
                float radius = i.corner.z * scale;
                float cloudRadius = i.cloud.y * scale;
                float cloudHeight = i.cloud.z * scale;

                float3 puffOffset = float3(i.puffOffset.x * cloudXf.x - i.puffOffset.z * cloudXf.y,
                                           i.puffOffset.y,
                                           i.puffOffset.x * cloudXf.y + i.puffOffset.z * cloudXf.x) * scale;
                float3 toPuff = cloudPos.xyz - cam + puffOffset;
                float dist = max(length(toPuff), 0.01);

                float opacity = cloudPos.w;
                opacity *= smoothstep(0.35, 1.3, dist / max(radius, 0.01));                                  // atravessando o tufo
                opacity *= i.extra.y > 0.5 ? 1.0 : 1.0 - smoothstep(0.7, 1.0, dist / (radius * _DetailDistance + 0.01)); // LOD sem salto

                if (opacity < 0.004)
                {
                    o.positionCS = float4(2, 2, 2, 1); // quad degenerado: nao gera pixels
                    return o;
                }

                // Vira para a posicao da camera (nao a rotacao): inclinar o aviao nao gira as nuvens.
                float3 facing = -toPuff / dist;
                float3 side = cross(float3(0, 1, 0), facing);
                side = dot(side, side) > 1e-5 ? normalize(side) : float3(1, 0, 0);
                float3 up = cross(facing, side);
                float s, c;
                sincos(i.corner.w, s, c);
                float3 axisX = side * c + up * s;
                float3 axisY = up * c - side * s;

                float3 cornerOffset = (axisX * i.corner.x + axisY * i.corner.y) * radius;
                cornerOffset.y *= i.extra.z;
                o.positionCS = TransformWorldToHClip(cam + toPuff + cornerOffset);

                // Nuvens alem do far clip continuam visiveis, coladas no fundo.
                #if UNITY_REVERSED_Z
                    o.positionCS.z = max(o.positionCS.z, o.positionCS.w * 1e-6);
                #else
                    o.positionCS.z = min(o.positionCS.z, o.positionCS.w * 0.999999);
                #endif

                float2 tile = float2(fmod(i.extra.x, 2.0), floor(i.extra.x * 0.5));
                o.uv.xy = (i.corner.xy * 0.5 + 0.5 + tile) * 0.5;
                o.uv.zw = (i.corner.xy * i.corner.z + i.puffOffset.xz) / _DetailScale;

                float3 sunDir = _HazeSunDir.xyz;
                float3 fromCloud = puffOffset + cornerOffset;
                float height01 = saturate(fromCloud.y / cloudHeight);
                float3 bulge = float3(fromCloud.x, fromCloud.y - cloudHeight * 0.4, fromCloud.z) / cloudRadius;

                o.light.x = dot(sunDir, axisX);
                o.light.y = dot(sunDir, axisY);
                o.light.z = saturate(-dot(sunDir, facing));
                o.light.w = lerp(_ShadowSide, 1.0, saturate(0.5 + 0.75 * dot(bulge, sunDir)));

                // A borda acesa vale para a silhueta da nuvem, nao para cada tufo.
                float3 fromAxis = fromCloud - float3(0, cloudHeight * 0.4, 0);
                fromAxis -= facing * dot(fromAxis, facing);
                o.rim = smoothstep(0.45, 0.95, length(fromAxis) / cloudRadius);

                half shade = lerp(1.0 - i.extra.w, 1.0, smoothstep(0.0, 0.6, height01)); // base de chuva
                o.sun.rgb = _CloudSun.rgb * (_SunStrength * shade);
                o.sun.w = fromCloud.y / (i.cloud.w * scale);
                // A mesma claridade da camada volumetrica (ver CloudDeck.shader): quem olha de baixo ve a base escura.
                half fromAbove = max(smoothstep(-0.3, 0.1, facing.y), height01);
                o.ambient.rgb = lerp(_CloudGround.rgb, _CloudSky.rgb * (0.65 + 0.35 * height01), fromAbove) * (_AmbientStrength * lerp(1.0, shade, 0.5));
                o.ambient.rgb += CloudCityGlow(toPuff.xz + cornerOffset.xz) * exp(-max(fromCloud.y, 0.0) / 2200.0); // vem do chao: perde forca com a altura
                o.ambient.w = opacity;
                float3 ray = toPuff + cornerOffset;
                o.screen = float3(dot(ray, _RayRight.xyz) / max(dot(_RayRight.xyz, _RayRight.xyz), 1e-6), dot(ray, _RayUp.xyz) / max(dot(_RayUp.xyz, _RayUp.xyz), 1e-6), dot(ray, _RayForward.xyz));
                o.depth = float3(dist, radius * 0.7 + 150.0, smoothstep(0.1, 1.0, dist * _PuffSoft.x));
                o.haze.w = CloudHazeAmount(length(toPuff.xz), float2(0.2, 0.4)) * CloudHazeBand(toPuff);
                o.haze.rgb = CloudHazeColor(toPuff / dist) * o.haze.w;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                // Ao longe le versoes menores das imagens: menos resolucao, como a camada volumetrica, e mais barato.
                half soft = i.depth.z;
                half4 puff = SAMPLE_TEXTURE2D_BIAS(_PuffAtlas, sampler_PuffAtlas, i.uv.xy, soft * _PuffSoft.y);
                half alpha = puff.a;
                half shade = 1.0h;

                if (_DeckAmount > 0.0h)
                {
                    half2 volume = SAMPLE_TEXTURE2D_LOD(_VolumeDepth, sampler_VolumeDepth, i.screen.xy / i.screen.z * 0.5 + 0.5 - _VolumeTexel.xy * 0.5, 0).rg;
                    float ahead = i.depth.x - DecodeCloudDistance(volume.x / max(volume.y, 0.004h));
                    i.ambient.w *= 1.0h - volume.y * saturate(ahead / i.depth.y + 0.3);
                }

                #if defined(_DETAIL)
                    half noise = SAMPLE_TEXTURE2D_BIAS(_DetailNoise, sampler_DetailNoise, i.uv.zw, soft * _PuffSoft.y).r;
                    half erosion = noise * _DetailStrength * (1.0h - alpha * 0.7h); // come mais a borda que o miolo
                    alpha = saturate((alpha - erosion) / (1.0h - erosion));
                    shade = 1.1h - 0.3h * noise; // quebra o aspecto liso de perto
                #endif

                alpha *= saturate(i.sun.w); // base plana

                half2 side = (puff.rg * 2.0h - 1.0h) * (_Relief * (1.0h - 0.4h * soft));
                half lit = saturate(puff.b + dot(side, i.light.xy)) * i.light.w;
                half backlit = i.light.z * i.light.z;
                lit *= shade * (1.0h - 0.4h * backlit * puff.a);                            // contra o sol o miolo escurece...
                lit += _SilverLining * backlit * backlit * (1.0h - puff.a * 0.85h) * i.rim; // ...e a borda acende

                half3 color = (i.sun.rgb * (lit * 0.8h) + i.ambient.rgb * (0.9h + 0.25h * puff.b)) * _Color.rgb; // proporcao que iguala a camada volumetrica
                color = CloudSoftClip(color) * (1.0h - i.haze.w) + i.haze.rgb;
                return half4(color, alpha * i.ambient.w);
            }
            ENDHLSL
        }
    }
}
