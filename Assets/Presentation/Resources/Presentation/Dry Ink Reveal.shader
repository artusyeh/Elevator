Shader "Elevator/Dry Ink Reveal"
{
    Properties
    {
        [PerRendererData] _MainTex ("Ink", 2D) = "white" {}
        _Sweep ("Brush position", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "CanUseSpriteAtlas"="False" }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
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
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
            };
            struct Interpolators
            {
                float4 position : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
            };
            sampler2D _MainTex;
            half _Sweep;

            Interpolators Vert(Vertex input)
            {
                Interpolators output;
                output.position = UnityObjectToClipPos(input.position);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }

            fixed4 Frag(Interpolators input) : SV_Target
            {
                fixed4 ink = tex2D(_MainTex, input.uv) * input.color;
                half bristles = sin(input.uv.y * 101) * .010 + sin(input.uv.y * 263) * .005;
                half skew = (input.uv.y - .5) * .065;
                half edge = lerp(-.09, 1.10, _Sweep) + skew + bristles;
                ink.a *= 1 - smoothstep(edge - .019, edge + .016, input.uv.x);
                return ink;
            }
            ENDCG
        }
    }
}
