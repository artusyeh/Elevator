Shader "The Elevator/Cat Coat"
{
    Properties
    {
        [MainTexture] _BaseMap("Coat detail", 2D) = "white" {}
        [MainColor] _BaseColor("Tint", Color) = (1,1,1,1)
        _BumpMap("Coat normal", 2D) = "bump" {}
        _BumpScale("Normal strength", Range(0,2)) = 1
        _Smoothness("Smoothness", Range(0,1)) = .22
        [HideInInspector] _Cull("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _BumpScale;
                half _Smoothness;
            CBUFFER_END

            struct Attributes
            {
                float4 position : POSITION;
                float3 normal : NORMAL;
                float4 tangent : TANGENT;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };
            struct Varyings
            {
                float4 clip : SV_POSITION;
                float3 world : TEXCOORD0;
                half3 normal : TEXCOORD1;
                half3 tangent : TEXCOORD2;
                half3 bitangent : TEXCOORD3;
                float2 uv : TEXCOORD4;
                half fog : TEXCOORD5;
                half3 vertexLighting : TEXCOORD6;
                half3 color : COLOR;
            };

            Varyings Vertex(Attributes v)
            {
                Varyings o;
                VertexPositionInputs position = GetVertexPositionInputs(v.position.xyz);
                VertexNormalInputs basis = GetVertexNormalInputs(v.normal, v.tangent);
                o.clip = position.positionCS;
                o.world = position.positionWS;
                o.normal = basis.normalWS;
                o.tangent = basis.tangentWS;
                o.bitangent = basis.bitangentWS;
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.fog = ComputeFogFactor(position.positionCS.z);
                o.vertexLighting = VertexLighting(o.world, o.normal);
                o.color = v.color.rgb;
                return o;
            }

            half4 Fragment(Varyings i) : SV_Target
            {
                half3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv), _BumpScale);
                half3 normalWS = NormalizeNormalPerPixel(TransformTangentToWorld(normalTS, half3x3(i.tangent, i.bitangent, i.normal)));
                InputData lighting = (InputData)0;
                lighting.positionWS = i.world;
                lighting.normalWS = normalWS;
                lighting.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.world);
                lighting.shadowCoord = TransformWorldToShadowCoord(i.world);
                lighting.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.clip);
                lighting.bakedGI = SampleSH(normalWS);
                lighting.shadowMask = half4(1,1,1,1);
                lighting.vertexLighting = i.vertexLighting;

                SurfaceData surface = (SurfaceData)0;
                surface.albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _BaseColor.rgb * i.color;
                surface.normalTS = normalTS;
                surface.smoothness = _Smoothness;
                surface.occlusion = 1;
                surface.alpha = 1;
                half4 shaded = UniversalFragmentPBR(lighting, surface);
                shaded.rgb = MixFog(shaded.rgb, i.fog);
                return shaded;
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask R
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            ENDHLSL
        }
    }
}
