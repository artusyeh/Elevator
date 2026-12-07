Shader "Elevator/Dialogue Portrait Tone"
{
    Properties
    {
        [PerRendererData] _MainTex ("Portrait", 2D) = "white" {}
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

            Interpolators Vert(Vertex input)
            {
                Interpolators output;
                output.position = UnityObjectToClipPos(input.position);
                output.color = input.color;
                output.uv = input.uv;
                return output;
            }

            fixed4 Frag(Interpolators input) : SV_Target
            {
                half4 portrait = tex2D(_MainTex, input.uv);
                half bottom = smoothstep(.105h, .27h, input.uv.y);
                half luminance = dot(portrait.rgb, half3(.2126h, .7152h, .0722h));
                half3 paper = luminance * half3(.85h, .81h, .74h) * input.color.rgb;
                return half4(paper, portrait.a * bottom * input.color.a);
            }
            ENDCG
        }
    }
}
