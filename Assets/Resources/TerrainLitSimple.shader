Shader "FSIM/TerrainLitSimple"
{
    // Versao leve do TerrainLit.shadergraph para as qualidades "Leve" e "Media". Mesmas cores e propriedades.
    // O ruido vem de uma textura (SimpleNoise.cs) em vez de ser calculado em cada pixel, e a luz e difusa simples.
    // Se mudar as contas no grafico, mude aqui tambem; se mudar so os valores do material, nao precisa.
    Properties
    {
        _Cor ("Cor", Color) = (0, 0, 0, 1)
        _Cor2 ("Cor 2", Color) = (0, 0, 0, 1)
        _SandColor ("Areia", Color) = (0, 0, 0, 1)
        _SnowColor ("Neve", Color) = (0, 0, 0, 1)
        _NoiseSize ("Ruido grande", Float) = 0
        _NoiseSize2 ("Ruido pequeno", Float) = 0
        _sandMinHeight ("Areia: altura minima", Float) = 0
        _sandMaxHeight ("Areia: altura maxima", Float) = 20
        _snowMinHeight ("Neve: altura minima", Float) = 0
        _snowMaxHeight ("Neve: altura maxima", Float) = 20
        _WorldOffset ("Deslocamento do mundo", Vector) = (0, 0, 0, 0)
        [NoScaleOffset] _SimpleNoise ("Ruido", 2D) = "gray" {}
    }

    HLSLINCLUDE
    #pragma target 3.0
    #include "../Shaders/SimpleSurface.hlsl"

    CBUFFER_START(UnityPerMaterial)
        half4 _Cor;
        half4 _Cor2;
        half4 _SandColor;
        half4 _SnowColor;
        float4 _WorldOffset;
        float _NoiseSize;
        float _NoiseSize2;
        float _sandMinHeight;
        float _sandMaxHeight;
        float _snowMinHeight;
        float _snowMaxHeight;
    CBUFFER_END

    TEXTURE2D(_SimpleNoise); SAMPLER(sampler_SimpleNoise);

    struct Attributes
    {
        float3 positionOS : POSITION;
        float3 normalOS   : NORMAL;
    };
    ENDHLSL

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "TerrainLitSimple"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 noiseUV    : TEXCOORD0; // xy ruido grande, zw pequeno
                float3 positionWS : TEXCOORD1;
                half3 normalWS    : TEXCOORD2;
                half3 ambient     : TEXCOORD3;
                half2 blend       : TEXCOORD4; // x areia, y neve
            };

            // As mesmas contas do grafico: a altura entra tambem nos limites.
            half HeightBlend(float height, float low, float high) { return (2.0 * height - low) / (high - low); }

            Varyings Vert(Attributes i)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(i.positionOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);

                float3 place = _WorldOffset.xyz - o.positionWS;
                o.noiseUV = place.xzxz * float4(_NoiseSize.xx, _NoiseSize2.xx) / NOISE_CELLS;
                o.blend.x = clamp(HeightBlend(place.y, _sandMinHeight, _sandMaxHeight), -100.0, 100.0);
                o.blend.y = clamp(HeightBlend(place.y, _snowMinHeight, _snowMaxHeight), -100.0, 100.0);
                o.ambient = AmbientLight(o.normalWS);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half noise = SAMPLE_TEXTURE2D(_SimpleNoise, sampler_SimpleNoise, i.noiseUV.xy).r
                           + SAMPLE_TEXTURE2D(_SimpleNoise, sampler_SimpleNoise, i.noiseUV.zw).r;
                half3 albedo = lerp(_Cor2.rgb, _Cor.rgb, noise * 0.5h);
                albedo = lerp(albedo, _SandColor.rgb, saturate(i.blend.x));
                albedo = lerp(albedo, _SnowColor.rgb, saturate(i.blend.y));

                return half4(SimpleSurface(albedo, normalize(i.normalWS), i.positionWS, i.positionCS, i.ambient), 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            float4 Vert(Attributes i) : SV_POSITION { return TransformObjectToHClip(i.positionOS); }
            half4 Frag() : SV_Target { return 0.0h; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            struct Varyings { float4 positionCS : SV_POSITION; half3 normalWS : TEXCOORD0; };
            Varyings Vert(Attributes i)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(i.positionOS);
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target { return half4(normalize(i.normalWS), 0.0h); }
            ENDHLSL
        }
    }
}
