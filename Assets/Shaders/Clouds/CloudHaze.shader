Shader "FSIM/Cloud Haze"
{
    // Faixa branca na linha do horizonte. Quatro cilindros em volta da camera, perto do far clip, cada um com uma parte da neblina:
    // o teste de profundidade normal faz montanhas mais distantes receberem mais partes, sem precisar da Depth Texture.
    // No chao a conta usa a distancia de cada pixel, por isso nao aparecem degraus. Fora da faixa nada e desenhado.
    SubShader
    {
        // 3003: depois da agua (3000) e antes das nuvens (3005 e 3010), que calculam a propria neblina.
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+3" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "CloudHaze"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "CloudLighting.hlsl"

            float4 _HazeShells;  // distancia de cada cilindro
            float4 _HazeHeights; // x ate o chao, y inclinacao da faixa, z 1 / comprimento

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 ray        : TEXCOORD0;
                float2 range      : TEXCOORD1; // trecho deste cilindro
            };

            // ring: xz no circulo, y = -1 embaixo ou +1 em cima. shell.x: 0 a 3.
            Varyings Vert(float3 ring : POSITION, float2 shell : TEXCOORD0)
            {
                Varyings o;
                int index = (int)(shell.x + 0.5);
                float start = _HazeShells[index];
                o.range = float2(start, index < 3 ? _HazeShells[index + 1] : 1e7);

                // Os cilindros param exatamente onde a faixa acaba: nenhum pixel e desenhado a toa.
                o.ray = float3(ring.x, ring.y * _HazeHeights.y, ring.z) * start;
                o.positionCS = TransformWorldToHClip(GetCameraPositionWS() + o.ray);

                #if UNITY_REVERSED_Z
                    o.positionCS.z = max(o.positionCS.z, o.positionCS.w * 1e-6);
                #else
                    o.positionCS.z = min(o.positionCS.z, o.positionCS.w * 0.999999);
                #endif
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float slope = i.ray.y / length(i.ray.xz);
                half band = CloudHazeBand(i.ray);
                float depth = -log(max(1.0 - band, 1e-4)) * 0.25; // um quarto da faixa em cada cilindro
                if (slope < 0.0)
                {
                    float reach = _HazeHeights.x / max(-slope, 1e-5);
                    depth = band * (CloudHazeDepth((clamp(reach, i.range.x, i.range.y) - _HazeShells.x) * _HazeHeights.z)
                                  - CloudHazeDepth((i.range.x - _HazeShells.x) * _HazeHeights.z));
                }
                return half4(CloudHazeColor(i.ray / length(i.ray)), 1.0 - exp(-depth));
            }
            ENDHLSL
        }
    }
}
