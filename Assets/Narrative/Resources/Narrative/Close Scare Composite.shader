Shader "Elevator/Close Scare Composite"
{
    Properties
    {
        [PerRendererData] _MainTex ("Frame", 2D) = "white" {}
        _Feather ("Edge fade", Range(0, 0.25)) = 0.11
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Cull Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"

            struct Vertex
            {
                float4 position : POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };
            struct Varying
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };
            sampler2D _MainTex;
            float _Feather;

            Varying Vert(Vertex input)
            {
                Varying output;
                output.position = UnityObjectToClipPos(input.position);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }

            fixed4 Frag(Varying input) : SV_Target
            {
                fixed4 pixel = tex2D(_MainTex, input.uv) * input.color;
                float2 edge = min(input.uv, 1 - input.uv);
                pixel.a *= smoothstep(0, max(0.001, _Feather), min(edge.x, edge.y));
                return pixel;
            }
            ENDCG
        }
    }
}
