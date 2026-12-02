Shader "The Elevator/Phone Photograph Shadow"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-10" "RenderType"="Transparent" }
        Pass
        {
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                float along = input.uv.y;
                float center = .48 + .14*sin(3.7*along) - .06*sin(9.2*along);
                float width = lerp(.22,.035,along) + .034*sin(16.3*along);
                float edge = 1-smoothstep(width*.36,width,abs(input.uv.x-center));
                float lengthFade = smoothstep(0,.12,along)*(1-smoothstep(.58,1,along));
                return half4(.004,.004,.005,saturate(edge*lengthFade*.84));
            }
            ENDHLSL
        }
    }
}
