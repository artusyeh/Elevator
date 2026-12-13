Shader "Elevator/Last Hallway/Hand Infection" {
    Properties {
        _BaseMap ("Skin", 2D) = "white" {}
        [Normal] _BumpMap ("Skin Normal", 2D) = "bump" {}
        _BaseColor ("Skin Color", Color) = (0.84, 0.82, 0.80, 1)
        _Smoothness ("Smoothness", Range(0, 1)) = 0.47
        _Cull ("Cull", Float) = 2
        [HideInInspector] _HandInfection ("Infection", Range(0, 1)) = 0
    }

    SubShader {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }

        Pass {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma editor_sync_compilation
            #pragma vertex vert
            #pragma fragment frag







            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Noise.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap);
            SAMPLER(sampler_BumpMap);
            CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor;
            float4 _BaseMap_ST;
            float _Smoothness;
            float _HandInfection;
            float4 _LeftWrist, _RightWrist;
            float _Cull;
            CBUFFER_END

            struct MeshData {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float4 tangent : TANGENT;
                float2 uv : TEXCOORD0;
            };

            struct Interpolators {
                float4 vertex : SV_POSITION;
                float3 worldPos : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float4 tangent : TEXCOORD2;
                float2 uv : TEXCOORD3;
                float3 skinPos : TEXCOORD4;
            };

            Interpolators vert (MeshData v) {
                Interpolators o;
                VertexPositionInputs position = GetVertexPositionInputs(v.vertex.xyz);
                o.vertex = position.positionCS;
                o.worldPos = position.positionWS;
                o.normal = TransformObjectToWorldNormal(v.normal);
                o.tangent = float4(TransformObjectToWorldDir(v.tangent.xyz), v.tangent.w * GetOddNegativeScale());
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.skinPos = v.vertex.xyz;
                if (_LeftWrist.w > 0)
                {
                    float3 l = o.worldPos - _LeftWrist.xyz;
                    float3 r = o.worldPos - _RightWrist.xyz;
                    o.skinPos = dot(l,l) < dot(r,r) ? l : r;
                    o.skinPos.z = length(o.skinPos);
                }
                return o;
            }

            half4 frag (Interpolators i) : SV_Target {
                half3 skin = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _BaseColor.rgb;
                float3 normal = normalize(i.normal);
                float3 tangent = i.tangent.xyz * rsqrt(max(dot(i.tangent.xyz, i.tangent.xyz), 0.0001));
                float3 bitangent = cross(normal, tangent) * i.tangent.w;
                float3 skinNormal = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv));
                normal = normalize(tangent * skinNormal.x + bitangent * skinNormal.y + normal * skinNormal.z);

                float2 uv = i.skinPos.xz * float2(46.0, 36.0);
                uv.x += i.skinPos.y * 21.0;
                float2 warp = float2(value_noise(uv * 0.73), value_noise(uv * 0.83 + 8.4));
                float folds = abs(value_noise(uv * 2.2 + warp * 1.15) - 0.5);
                float broad = value_noise(uv * 0.86 + warp * 0.75);
                float reach = _HandInfection * 0.24 - 0.035;
                float spread = (1.0 - smoothstep(reach - 0.031, reach + 0.019,
                    i.skinPos.z + (broad - 0.5) * 0.046)) * smoothstep(0.02, 0.27, _HandInfection);
                spread *= smoothstep(-0.20, -0.098, i.skinPos.z);
                float vein = (1.0 - smoothstep(0.030, 0.130, folds)) * spread;
                float stain = smoothstep(0.48, 0.78, broad) * spread;
                float infected = saturate((vein * 0.88 + stain * 0.42));

                float3 albedo = lerp(skin, skin * float3(0.43, 0.075, 0.085) + float3(0.014, 0.001, 0.003), infected);
                float3 view = normalize(GetWorldSpaceViewDir(i.worldPos));
                float diffuse = saturate(dot(normal, normalize(view * 0.7 + float3(-0.3, 0.72, 0.2))));
                float facing = saturate(dot(normal, view));
                float glint = pow(facing, 7.0) * _Smoothness * 0.018;
                float3 color = albedo * (0.045 + diffuse * 0.17) + glint;
                color += float3(0.010, 0.001, 0.001) * vein;
                return half4(color, 1.0);
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
