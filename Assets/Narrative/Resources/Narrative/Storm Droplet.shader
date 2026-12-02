Shader "The Elevator/Storm Droplet"
{
    Properties
    {
        _Tint ("Tint", Color) = (.92,.91,.88,1)
        _Shape ("Shape", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            ZWrite Off
            ZTest LEqual
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            half4 _Tint;
            float _Shape;
            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; float distance : TEXCOORD1; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 world = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(world);
                output.color = input.color;
                output.uv = input.uv;
                output.distance = length(world - _WorldSpaceCameraPos);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv=input.uv;
                float centre=abs(uv.x-.5);
                float roundedEnd=smoothstep(0,.20,uv.y)*(1-smoothstep(.41,1,uv.y));
                float width=lerp(.20,.48,roundedEnd);
                float streak=roundedEnd*(1-smoothstep(.08,width,centre));
                float drop=1-smoothstep(.20,.50,length(uv-.5));
                float nearFade=smoothstep(.25,1.45,input.distance);
                float distantFade=1-smoothstep(13,24,input.distance);
                float opacity=lerp(streak,drop,_Shape)*input.color.a*nearFade*distantFade;
                return half4(input.color.rgb*_Tint.rgb,opacity);
            }
            ENDHLSL
        }
    }
}
