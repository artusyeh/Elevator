Shader "Alley/Weathered Notice"
{
    Properties
    {
        [MainTexture] _BaseMap("Printed notice", 2D) = "white" {}
        [MainColor] _BaseColor("Paper tint", Color) = (1,1,1,1)
        _Smoothness("Paper smoothness", Range(0,1)) = .1
        _DetailAlbedoMapScale("Weathering", Range(0,1)) = .65
        [HideInInspector] _Metallic("Metallic", Float) = 0
        [HideInInspector] _Cull("Cull", Float) = 2
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "UniversalMaterialType"="Lit" }
        HLSLINCLUDE
            #define InitializeStandardLitSurfaceData InitializePrintedSurface
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #undef InitializeStandardLitSurfaceData

            float PaperHash(float2 cell)
            {
                return frac(52.9829189 * frac(dot(cell, float2(.06711056, .00583715))));
            }

            float PaperNoise(float2 uv)
            {
                float2 cell = floor(uv);
                float2 blend = frac(uv);
                blend = blend * blend * (3 - 2 * blend);
                return lerp(lerp(PaperHash(cell), PaperHash(cell + float2(1, 0)), blend.x),
                            lerp(PaperHash(cell + float2(0, 1)), PaperHash(cell + 1), blend.x), blend.y);
            }

            float MaskingTape(float2 uv, float2 center, float slope)
            {
                float2 offset = uv - center;
                offset.y += slope * offset.x;
                float roughEnd = PaperNoise(float2(9, uv.y * 480)) * .006;
                float edge = min(.124 - roughEnd - abs(offset.x), .023 - abs(offset.y));
                return smoothstep(0, max(.001, fwidth(edge)), edge);
            }

            void InitializeStandardLitSurfaceData(float2 uv, out SurfaceData surface)
            {
                InitializePrintedSurface(uv, surface);
                float2 sides = min(uv, 1 - uv);
                float grain = PaperNoise(uv * 158);
                float edge = min(sides.x, sides.y);
                float grime = (1 - smoothstep(.005, .14, edge + grain * .024)) *
                    lerp(.28, .89, PaperNoise(uv * float2(12, 9)));
                float runoff = smoothstep(.55, .88, PaperNoise(uv * float2(41, 3))) *
                    (1 - smoothstep(.02, .47, sides.y));
                float tape = max(MaskingTape(uv, float2(.30, .970), -.08),
                    .68 * MaskingTape(uv, float2(.77, .032), .10));

                float amount = _DetailAlbedoMapScale;
                half3 inkAndPaper = surface.albedo;
                inkAndPaper *= lerp(1, half3(.72, .65, .48), amount * (grime + runoff * .36));
                inkAndPaper *= lerp(.83, 1, smoothstep(.001, .009, edge + grain * .002));
                // The translucent adhesive darkens the paper while retaining the printed border.
                surface.albedo = lerp(inkAndPaper, inkAndPaper * half3(.78, .71, .52), tape * amount);
                surface.smoothness = lerp(surface.smoothness, .31, tape * amount);
            }

        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex LitPassVertex
            #pragma fragment LitPassFragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _FORWARD_PLUS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ LIGHTMAP_SHADOW_MIXING
            #pragma multi_compile _ SHADOWS_SHADOWMASK
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile _ DIRLIGHTMAP_COMBINED
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            Cull [_Cull]
            ZWrite On
            ColorMask 0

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
            Cull [_Cull]
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormalsOnly" }
            Cull [_Cull]
            ZWrite On

            HLSLPROGRAM
            #pragma vertex DepthNormalsVertex
            #pragma fragment DepthNormalsFragment
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitDepthNormalsPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "Meta"
            Tags { "LightMode"="Meta" }
            Cull Off

            HLSLPROGRAM
            #pragma vertex UniversalVertexMeta
            #pragma fragment UniversalFragmentMetaLit
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitMetaPass.hlsl"
            ENDHLSL
        }
    }
}
