Shader "Elevator/Last Hallway/Tentacle" {
    Properties {
        _SkinColor ("Skin", Color) = (0.31, 0.14, 0.16, 1)
        _VeinColor ("Veins", Color) = (0.105, 0.038, 0.047, 1)
        _Smoothness ("Wetness", Range(0, 1)) = 0.55
        _Movement ("Movement", Range(0, 0.3)) = 0.15
        [HideInInspector] _Coil ("Follow Mesh Path", Float) = 0
        [HideInInspector] _CoilWidth ("Coil Width", Float) = 1
        _Tentacle ("Growth, reach, phase, grip", Vector) = (0, 0, 0, 0)
    }

    SubShader {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
        float4 _SkinColor;
        float4 _VeinColor;
        float4 _Tentacle;
        float _Smoothness;
        float _Movement;
        float _Coil;
        float _CoilWidth;
        CBUFFER_END

        float4 _DeathLighting;
        float _CaptureFill;

        float3 tentaclePosition (float3 vertex, float length, float3 center) {
            float growth = _Tentacle.x;
            float reach = _Tentacle.y;
            float seed = _Tentacle.z;
            float grip = _Tentacle.w;
            float speed = 1.75 + 0.57 * sin(seed * 1.71);
            float phase = _DeathLighting.z * speed - length * 5.4 + seed;
            float weight = length * length * growth;
            float pulse = _DeathLighting.x;

            if (_Coil > 0.5) {
                float tip = smoothstep(0.0, 0.15, growth * 1.16 - length);
                float3 wrapped = lerp(center, vertex, tip * _CoilWidth);
                float flex = length * length;
                float breath = sin(_DeathLighting.z * 2.1 - length * 7.2 + seed);
                wrapped.x += (sin(phase) * (0.049 - grip * 0.022) + breath * grip * 0.035) * flex;
                wrapped.y += (breath * 0.041 + pulse * 0.019) * flex;
                wrapped.z += cos(phase + length * 1.7) * flex * 0.028 - grip * flex * 0.035;
                return wrapped;
            }

            float3 position = vertex * max(0.004, growth);
            float sway = _Movement * (0.72 + 0.28 * cos(seed * 1.47)) * (1.0 - grip * 0.66);
            position.xz += float2(sin(phase), cos(phase * 0.79 + seed * 0.24)) * weight * sway;
            position.y += sin(phase * 0.83) * weight * sway * 0.34;
            position.xz += float2(0.20, 0.38) * reach * weight;

            float hook = smoothstep(0.46, 1.0, length) * growth;
            float handedness = sin(seed * 1.83) < 0.0 ? -1.0 : 1.0;
            position.x += handedness * hook * grip * 0.13;
            position.y -= hook * grip * 0.095;
            position.z += hook * grip * 0.10;
            position.y += pulse * weight * (0.031 + grip * 0.026);
            return position;
        }

        struct DepthMesh {
            float4 vertex : POSITION;
            float3 normal : NORMAL;
            float2 bendUV : TEXCOORD1;
            float2 centerXY : TEXCOORD2;
            float2 centerZ : TEXCOORD3;
        };
        struct DepthPoint {
            float4 vertex : SV_POSITION;
            float3 normal : TEXCOORD0;
            float along : TEXCOORD1;
        };

        DepthPoint depthVert (DepthMesh v) {
            DepthPoint o;
            o.vertex = TransformObjectToHClip(tentaclePosition(v.vertex.xyz, v.bendUV.y, float3(v.centerXY, v.centerZ.x)));
            o.normal = TransformObjectToWorldNormal(v.normal);
            o.along = v.bendUV.y;
            return o;
        }

        void clip_growth (float along) {
            clip(_Tentacle.x - 0.003);
            if (_Coil > 0.5) clip(_Tentacle.x * 1.16 - along);
        }

        half4 depthFrag (DepthPoint i) : SV_Target {
            clip_growth(i.along);
            return 0;
        }

        half4 normalsFrag (DepthPoint i) : SV_Target {
            clip_growth(i.along);
            return half4(normalize(i.normal), 0);
        }

        ENDHLSL

        Pass {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma editor_sync_compilation
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _FORWARD_PLUS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog

            #include "Noise.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct MeshData {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float4 tangent : TANGENT;
                float2 uv : TEXCOORD0;
                float2 bendUV : TEXCOORD1;
                float2 centerXY : TEXCOORD2;
                float2 centerZ : TEXCOORD3;
            };

            struct Interpolators {
                float4 vertex : SV_POSITION;
                float3 worldPos : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float4 tangent : TEXCOORD2;
                float2 uv : TEXCOORD3;
                float fog : TEXCOORD4;
                float along : TEXCOORD5;
            };

            Interpolators vert (MeshData v) {
                Interpolators o;
                float3 position = tentaclePosition(v.vertex.xyz, v.bendUV.y, float3(v.centerXY, v.centerZ.x));
                VertexPositionInputs inputs = GetVertexPositionInputs(position);
                o.vertex = inputs.positionCS;
                o.worldPos = inputs.positionWS;
                o.normal = TransformObjectToWorldNormal(v.normal);
                o.along = v.bendUV.y;
                o.tangent = float4(TransformObjectToWorldDir(v.tangent.xyz), v.tangent.w * GetOddNegativeScale());
                o.uv = v.uv;
                o.fog = ComputeFogFactor(o.vertex.z);
                return o;
            }

            half4 frag (Interpolators i) : SV_Target {
                clip_growth(i.along);
                float3 normal = normalize(i.normal);
                float3 tangent = normalize(i.tangent.xyz);
                float3 bitangent = cross(normal, tangent) * i.tangent.w;
                float2 skinUV = i.uv * float2(38, 12);
                float grit = material_noise(i.uv * float2(96, 140));
                float fibre = material_noise(skinUV);
                float ridge = sin(i.uv.x * 75.398 + 3.8 * fibre + 10.0 * i.uv.y);
                float fold = sin(i.uv.x * 31.416 - 16.0 * i.uv.y + 5.0 * fibre);
                float vein = smoothstep(0.46, 0.82, fibre * 0.72 + ridge * 0.20);
                float3 skinNormal = normalize(float3(ridge * 0.11 + fold * 0.12,
                    (grit - 0.5) * 0.18 + fold * 0.16, 1.0));
                normal = normalize(tangent * skinNormal.x + bitangent * skinNormal.y + normal * skinNormal.z);

                InputData data = (InputData)0;
                data.positionWS = i.worldPos;
                data.normalWS = normal;
                data.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.worldPos);
                data.shadowCoord = TransformWorldToShadowCoord(i.worldPos);
                data.bakedGI = SampleSH(normal);
                data.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.vertex);
                data.shadowMask = half4(1, 1, 1, 1);

                SurfaceData surface = (SurfaceData)0;
                surface.albedo = lerp(_SkinColor.rgb, _VeinColor.rgb, vein) * (0.69 + grit * 0.36 + fold * 0.075);
                surface.alpha = 1;
                surface.normalTS = half3(0, 0, 1);
                surface.occlusion = 0.78 + 0.22 * grit;
                surface.smoothness = saturate(_Smoothness + vein * 0.09 - grit * 0.15 - abs(fold) * 0.08);
                float rim = 1.0 - saturate(dot(data.viewDirectionWS, normal));
                surface.emission = float3(0.045, 0.013, 0.017) * rim * rim * (0.20 + _DeathLighting.x * 0.28);

                float nearCapture = _CaptureFill * (1.0 - smoothstep(0.42, 1.60, length(GetWorldSpaceViewDir(i.worldPos))));
                float bounce = saturate(dot(normal, float3(-0.30, 0.82, 0.49)));
                surface.emission += float3(0.075, 0.082, 0.073) * nearCapture * (0.12 + 0.56 * bounce + 0.24 * rim);
                surface.smoothness *= 1.0 - 0.13 * nearCapture;

                half4 color = UniversalFragmentPBR(data, surface);
                color.rgb = MixFog(color.rgb, i.fog);
                return color;
            }
            ENDHLSL
        }

        Pass {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ColorMask 0

            HLSLPROGRAM
            #pragma editor_sync_compilation
            #pragma vertex shadowVert
            #pragma fragment depthFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            DepthPoint shadowVert (DepthMesh v) {
                DepthPoint o;
                float3 pos = TransformObjectToWorld(tentaclePosition(v.vertex.xyz, v.bendUV.y, float3(v.centerXY, v.centerZ.x)));
                o.normal = TransformObjectToWorldNormal(v.normal);
                o.along = v.bendUV.y;
                float3 direction = _LightDirection;
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    direction = normalize(_LightPosition - pos);
                #endif
                o.vertex = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(pos, o.normal, direction)));
                return o;
            }
            ENDHLSL
        }

        Pass {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma editor_sync_compilation
            #pragma vertex depthVert
            #pragma fragment depthFrag
            ENDHLSL
        }

        Pass {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma editor_sync_compilation
            #pragma vertex depthVert
            #pragma fragment normalsFrag
            ENDHLSL
        }

    }
}
