Shader "Elevator/Detached Shadow"
{
    Properties
    {
        _Tint("Tint", Color)=(.002,.003,.004,.90)
        _Still("Static impact mark", Float)=0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            ZWrite Off
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                float _Still;
            CBUFFER_END
            struct Attributes { float4 position : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 position : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.position=TransformObjectToHClip(input.position.xyz);
                output.uv=input.uv;
                return output;
            }
            half4 Frag(Varyings input):SV_Target
            {
                float2 p=input.uv*2-1;
                float angle=atan2(p.y,p.x);
                float ripple=sin(angle*6+length(p)*13-_Time.y*2.6*(1-_Still))*.095;
                float radius=length(p)+ripple;
                float edge=1-smoothstep(.36,lerp(.98,.61,_Still),radius);
                return half4(_Tint.rgb,_Tint.a*edge);
            }
            ENDHLSL
        }
    }
}
