Shader "Hidden/FSIM/Height"
{
    // So no editor: guarda a altura do terreno no lugar da cor (ShoreMapBaker.cs).
    SubShader
    {
        Pass
        {
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"

            struct Varyings
            {
                float4 position : SV_POSITION;
                float height    : TEXCOORD0;
            };

            Varyings Vert(float4 vertex : POSITION)
            {
                Varyings o;
                o.position = UnityObjectToClipPos(vertex);
                o.height = mul(unity_ObjectToWorld, vertex).y;
                return o;
            }

            float4 Frag(Varyings i) : SV_Target { return i.height; }
            ENDHLSL
        }
    }
}
