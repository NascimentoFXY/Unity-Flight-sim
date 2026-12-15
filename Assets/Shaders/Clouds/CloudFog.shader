Shader "FSIM/Cloud Fog"
{
    Properties
    {
        _Color ("Cor", Color) = (1, 1, 1, 1)
        _SunStrength ("Sol", Range(0, 2)) = 0.3
        _AmbientStrength ("Ambiente", Range(0, 2)) = 0.6
        _NearPlane ("Distancia da primeira camada (m)", Float) = 60
        _FarPlane ("Distancia da segunda camada (m)", Float) = 250
        _NearOpacity ("Opacidade da primeira camada", Range(0, 1)) = 0.55
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+11" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "CloudFog"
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

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _SunStrength;
                half _AmbientStrength;
                float _NearPlane;
                float _FarPlane;
                half _NearOpacity;
                half _FogDensity;
                half _FogShade;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color       : TEXCOORD0;
                float depth       : TEXCOORD1;
            };

            Varyings Vert(float3 corner : POSITION)
            {
                Varyings o;
                o.depth = corner.z > 0.5 ? _FarPlane : _NearPlane;
                o.positionCS = float4(corner.xy, 0.5, 1.0); // cobre a tela inteira

                half3 ambient = _CloudSky.rgb * _AmbientStrength + CloudCityGlow(0.0) * 0.6h;
                o.color.rgb = CloudSoftClip((_CloudSun.rgb * _SunStrength + ambient) * _Color.rgb * _FogShade);
                o.color.a = _FogDensity * (corner.z > 0.5 ? 1.0h : _NearOpacity);
                return o;
            }

            half4 Frag(Varyings i, out float outDepth : SV_Depth) : SV_Target
            {
                outDepth = CloudDeviceDepth(i.depth * (0.4 + 1.2 * CloudGrain(i.positionCS.xy)));
                return i.color;
            }
            ENDHLSL
        }
    }
}
