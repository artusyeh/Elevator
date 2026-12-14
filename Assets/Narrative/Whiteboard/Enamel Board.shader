Shader "Elevator/Enamel Board"
{
    Properties
    {
        [MainTexture] _BaseMap("Enamel", 2D) = "white" {}
        [MainColor] _BaseColor("Powered tint", Color) = (.75, .76, .71, 1)
        _Wear("Enamel wear", Range(0, 1)) = .78
        _Cull("Cull", Float) = 2
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Name "Enamel"
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _Wear;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half fog : TEXCOORD1; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.fog = ComputeFogFactor(output.positionCS.z);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return output;
            }

            float GrainHash(float2 cell)
            {
                return frac(52.9829189 * frac(dot(cell, float2(.06711056, .00583715))));
            }

            float WearNoise(float2 uv)
            {
                float2 cell = floor(uv);
                float2 blend = frac(uv);
                blend = blend * blend * (3 - 2 * blend);
                return lerp(lerp(GrainHash(cell), GrainHash(cell + float2(1, 0)), blend.x),
                    lerp(GrainHash(cell + float2(0, 1)), GrainHash(cell + 1), blend.x), blend.y);
            }

            float EraserPass(float2 uv, float2 center, float2 size, float slope)
            {
                float2 local = uv - center;
                local.y += slope * local.x + .12 * local.x * local.x;
                float drag = WearNoise(float2(uv.x * 29, local.y * 280));
                return (1 - smoothstep(.18, 1, length(local / size))) * lerp(.30, 1, drag);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv;
                float2 edge = min(uv, 1 - uv) * float2(1.30, .85);
                float rim = min(edge.x, edge.y);
                half3 enamel = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).rgb;
                half mottling = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv.yx * .84 + .08).g;
                float unevenEdge = WearNoise(uv * 37);
                float edgeDirt = (1 - smoothstep(.003, .040, rim)) * lerp(.24, .86, unevenEdge);
                float lowerRail = (1 - smoothstep(.008, .088, uv.y)) * WearNoise(uv * float2(19, 33));
                float chips = (1 - smoothstep(.001, .014, rim)) *
                    smoothstep(.69, .84, WearNoise(uv * float2(220, 159))) * unevenEdge;
                float smears = EraserPass(uv, float2(.28, .48), float2(.26, .066), -.083)
                    + .72 * EraserPass(uv, float2(.73, .70), float2(.23, .061), .12)
                    + 1.08 * EraserPass(uv, float2(.68, .19), float2(.34, .082), -.067);
                enamel *= 1 - smears * _Wear * (.12 + .20 * (1 - mottling));
                enamel = lerp(enamel, enamel * half3(.67, .59, .44), _Wear * saturate(edgeDirt + lowerRail * .44));
                enamel = lerp(enamel, half3(.28, .28, .24), chips * _Wear);
                enamel *= lerp(.32, 1, smoothstep(.001, .0045, rim));

                // Four recessed slotted fasteners, shaded in the same light as the board.
                float2 screw = (edge - float2(.018, .018)) * sign(uv - .5);
                float radius = length(screw);
                float aa = max(.0005, fwidth(radius));
                half oxidation = (1 - smoothstep(.008, .022, radius)) * lerp(.25, .7, unevenEdge);
                half washer = 1 - smoothstep(.008, .008 + aa, radius);
                half head = 1 - smoothstep(.0057, .0057 + aa, radius);
                float2 slot = float2(dot(screw, float2(.84, .54)), dot(screw, float2(-.54, .84)));
                half groove = (1 - smoothstep(.0006, .0014, abs(slot.y))) *
                    (1 - smoothstep(.0038, .0047, abs(slot.x)));
                half glint = saturate(.54 + dot(screw, float2(-35, 66)));
                enamel = lerp(enamel, enamel * half3(.71, .59, .40), oxidation * _Wear);
                enamel = lerp(enamel, half3(.20, .20, .17), washer);
                enamel = lerp(enamel, lerp(half3(.22, .23, .21), half3(.75, .76, .70), glint), head);
                enamel = lerp(enamel, half3(.17, .17, .15), groove * head);
                return half4(MixFog(enamel * _BaseColor.rgb, input.fog), 1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Unlit/DepthOnly"
    }
}
