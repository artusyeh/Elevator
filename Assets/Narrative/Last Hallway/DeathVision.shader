Shader "Elevator/Last Hallway/Death Vision" {
    Properties {
        _PulseColor ("Heartbeat Color", Color) = (0.22, 0.035, 0.03, 1)
    }
    SubShader {
        Tags { "RenderPipeline"="UniversalPipeline" }

        ZWrite Off
        Cull Off
        ZTest Always

        Pass {
            HLSLPROGRAM
            #pragma editor_sync_compilation
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Noise.hlsl"

            CBUFFER_START(UnityPerMaterial)
            float4 _PulseColor;
            CBUFFER_END

            TEXTURE2D(_BlitTexture);
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            float4 _LastHallwayOrigin;

            float4 _DeathVision;
            float4 _DeathLighting;
            float4 _HeartbeatSettings;
            float4 _Hallway;
            float4 _VisionFocus;
            float _MissedFocus;
            float4 _EyeShape;

            struct MeshData {
                uint vertexID : SV_VertexID;
            };

            struct Interpolators {
                float4 posCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Interpolators vert (MeshData v) {
                Interpolators o;
                o.posCS = GetFullScreenTriangleVertexPosition(v.vertexID);
                o.uv    = GetFullScreenTriangleTexCoord   (v.vertexID);
                return o;
            }

            float3 blur_samples (float2 uv, float2 first, float2 second) {
                float2 offsets[4] = { first, -first, second, -second };
                float3 color = 0;
                [unroll]
                for (int tap = 0; tap < 4; tap++) {
                    color += SAMPLE_TEXTURE2D(_BlitTexture, sampler_LinearClamp, uv + offsets[tap]).rgb;
                }
                return color;
            }

            float4 frag (Interpolators i) : SV_Target {
                float2 uv = i.uv;
                float time = _DeathLighting.z;
                float pulse = _DeathLighting.x;
                float2 centered = uv - 0.5;
                float clarity = _VisionFocus.w;

                float rawDepth = SampleSceneDepth(uv);
                float depth = LinearEyeDepth(rawDepth, _ZBufferParams);

                float nearby = 1.0 - smoothstep(1.5, max(3.0, _Hallway.y), depth);

                float sides = smoothstep(0.035, 0.25, abs(centered.x));
                float border = 1.0 - smoothstep(0.36, 0.5, abs(centered.x));
                float squeeze = _Hallway.x * nearby * sides * border * lerp(1.0, 0.52, clarity);

                float radius = dot(centered, centered);
                float distort = 1.0 + radius * _DeathVision.x;
                float scale = 1.0 - _DeathVision.x * 0.58 - _DeathVision.y * 2.0;
                float pressure = pulse * _HeartbeatSettings.z * (1.0 + _HeartbeatSettings.w * 0.72);
                uv = centered * distort * scale * (1.0 - pressure * (0.25 + radius)) + 0.5;
                uv.x += centered.x * squeeze * (1.0 - abs(centered.x) * 2.0);

                float2 noiseUV = i.uv * 4.0 + float2(time * 0.22, -time * 0.16);
                float2 drift = float2(value_noise(noiseUV), value_noise(noiseUV + 8.2)) - 0.5;
                uv += drift * (_DeathVision.x * 0.055);

                float2 offset = float2(_DeathVision.y, _DeathVision.y * 0.16) * (0.25 + radius) * lerp(1.0, 0.38, clarity);
                float r = SAMPLE_TEXTURE2D(_BlitTexture, sampler_LinearClamp, uv + offset).r;
                float g = SAMPLE_TEXTURE2D(_BlitTexture, sampler_LinearClamp, uv - offset).g;
                float b = SAMPLE_TEXTURE2D(_BlitTexture, sampler_LinearClamp, uv).b;
                float3 color = float3(r, g, b);

                float2 secondUV = uv + float2(1.0 + 0.18 * sin(time * 0.9), 0.24 * sin(time * 0.7)) * _Hallway.z;
                float3 secondImage = SAMPLE_TEXTURE2D(_BlitTexture, sampler_LinearClamp, secondUV).rgb;
                color = lerp(color, secondImage, _DeathLighting.w * lerp(1.0, 0.35, clarity));

                float edgeDistance = length(centered * float2(0.88, 1.0));
                float weakness = _VisionFocus.x;
                float blink = _DeathVision.w;
                float clearRadius = lerp(0.36, 0.065, weakness) + 0.12 * clarity - 0.15 * _MissedFocus;
                float peripheral = smoothstep(clearRadius, 0.68, edgeDistance);
                float centerBlur = (weakness * weakness * 0.46 + blink * lerp(0.10, 0.20, weakness))
                    * lerp(1.0, 0.13, clarity);
                float edgeBlur = (smoothstep(0.03, 0.68, weakness) * _VisionFocus.y * 0.72 + blink * 0.29)
                    * lerp(1.0, 0.64, clarity);
                centerBlur += 0.34 * _MissedFocus * _MissedFocus;
                edgeBlur += 0.60 * _MissedFocus;
                float unfocus = saturate(centerBlur + peripheral * edgeBlur);
                float blurRadius = unfocus * _VisionFocus.z;

                if (blurRadius > 0.35) {
                    float2 stepUV = blurRadius / _ScaledScreenParams.xy;
                    float2 dx = float2(stepUV.x, 0.0);
                    float2 dy = float2(0.0, stepUV.y);
                    float2 da = (dx + dy) * 0.43;
                    float2 db = (dx - dy) * 0.43;

                    float3 soft = color * 0.16;
                    soft += blur_samples(uv, dx * 0.34, dy * 0.34) * 0.10;
                    soft += blur_samples(uv, da, db) * 0.075;
                    soft += blur_samples(uv, dx * 0.91, dy * 0.91) * 0.035;
                    color = lerp(color, soft, smoothstep(0.35, 5.0, blurRadius));
                }

                float infectionDepth = SampleSceneDepth(uv);
                #if !UNITY_REVERSED_Z
                    infectionDepth = lerp(UNITY_NEAR_CLIP_VALUE, 1.0, infectionDepth);
                #endif
                float3 location = ComputeWorldSpacePosition(uv, infectionDepth, UNITY_MATRIX_I_VP);
                float3 relative = location - _LastHallwayOrigin.xyz;
                float reach = _LastHallwayOrigin.w;
                float ground = 1.0 - smoothstep(0.03, 0.17, abs(relative.y));
                float ceiling = 1.0 - smoothstep(0.11, 0.26, abs(relative.y - 2.67));
                float2 pattern = relative.xz * float2(1.6, 0.95);
                float coarse = value_noise(pattern);
                float threads = value_noise(pattern * 5.5 + float2(coarse, value_noise(pattern + 9.1)) * 2.4);
                float spread = 1.0 - smoothstep(reach * 6.7, reach * 6.7 + 1.2, length(relative.xz) + coarse * 1.6);
                float veins = (1.0 - smoothstep(0.026, 0.104, abs(threads - 0.51))) * smoothstep(0.29, 0.66, coarse);
                float infection = spread * veins * max(ground, ceiling * 0.55) * reach;
                color = lerp(color, color * float3(0.52, 0.23, 0.25) + float3(0.029, 0.003, 0.004)
                    * (0.45 + pulse * 0.90), infection * 0.92);

                float edge = smoothstep(0.14, 0.60, edgeDistance);
                float red = pulse * _HeartbeatSettings.x * lerp(0.045, 1.0, edge);
                float3 tinted = color * float3(0.70, 0.34, 0.30) + _PulseColor.rgb * 0.09;
                color = lerp(color, tinted, red);

                float deathEdge = smoothstep(0.20, 0.64, edgeDistance);
                color *= 1.0 - deathEdge * _DeathVision.z;
                float gray = dot(color, float3(0.2126, 0.7152, 0.0722));
                color = lerp(color, gray.xxx, _MissedFocus * (0.10 + 0.23 * deathEdge));
                color *= 1.0 - _MissedFocus * (0.045 + 0.24 * deathEdge);
                color *= 1.0 - edge * pulse * _HeartbeatSettings.y * (1.0 + 0.18 * _HeartbeatSettings.w);

                float x = centered.x * 2.0;
                float curve = x * x * _EyeShape.x;
                float upper = lerp(0.62, 0.12, blink) - curve * blink * 0.62 + x * 0.028 * blink;
                float lower = lerp(-0.61, -0.31, blink) + curve * blink * 0.32 - x * 0.016 * blink;
                float softness = 0.080 + _EyeShape.y;
                float upperShade = smoothstep(upper - softness, upper + softness, centered.y);
                float lowerShade = 1.0 - smoothstep(lower - softness, lower + softness, centered.y);
                float lidShade = blink * (upperShade * 0.35 + lowerShade * 0.14);
                float shut = _EyeShape.z;
                float finalUpper = 0.63 - shut * (0.73 + curve * 0.44 - x * 0.034);
                float finalLower = -0.63 + shut * (0.49 + curve * 0.28 + x * 0.018);
                float aperture = (1.0 - smoothstep(finalUpper - softness, finalUpper + softness, centered.y))
                    * smoothstep(finalLower - softness, finalLower + softness, centered.y);
                lidShade = 1.0 - (1.0 - lidShade) * lerp(1.0, aperture, smoothstep(0.0, 0.45, shut));
                return float4(color * (1.0 - lidShade) * (1.0 - _DeathLighting.y), 1.0);

            }
            ENDHLSL
        }
    }
}
