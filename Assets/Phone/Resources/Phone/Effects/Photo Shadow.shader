Shader "The Elevator/Phone Photograph Shadow"
{
    Properties { _PuddleReflection("Puddle Reflection", Float) = 0 }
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
            float _PuddleReflection;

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
                if (_PuddleReflection > .5)
                {
                    float y = input.uv.y;
                    float x = input.uv.x - .52 + .022 * sin(y * 88 + _Time.y * 2)
                              + .017 * sin(y * 43 - _Time.y * 3);
                    float torsoWidth = .052 + .065 * smoothstep(.16,.58,y);
                    float dress = (1-smoothstep(torsoWidth*.74,torsoWidth,abs(x))) *
                                  smoothstep(.17,.24,y) * (1-smoothstep(.66,.76,y));
                    float head = 1-smoothstep(.73,1,length(float2(x/.045,(y-.80)/.085)));
                    float hat = 1-smoothstep(.63,1,length(float2(x/.115,(y-.86)/.019)));
                    float armWidth = .020 + .007*sin(y*26);
                    float arms = (1-smoothstep(.009,armWidth,abs(abs(x)-(.12+.04*sin(y*3))))) *
                                 smoothstep(.22,.32,y) * (1-smoothstep(.54,.66,y));
                    float outline = max(dress,max(head,max(hat,arms)));
                    float surface = .72 + .28*sin(y*143+x*83+_Time.y*3);
                    return half4(lerp(half3(.005,.008,.012),half3(.25,.29,.33),dress*.70), outline*surface*.64);
                }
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
