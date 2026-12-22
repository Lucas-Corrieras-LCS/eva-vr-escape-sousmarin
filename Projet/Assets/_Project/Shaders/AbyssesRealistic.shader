// Rendu « réaliste » pour Quest 2 (remplace la DA « illustration » trop cartoon).
//
// Coût proche du Simple Lit d'URP, rendu proche du Lit :
//   - texture complète (tôles, rivets, rayures, crasse) et normal map : les surfaces ont du relief ;
//   - éclairage baké (lightmaps, sondes) + lumières temps réel de la cabine, comme avant ;
//   - reflets des sondes de réflexion (projection en boîte dans les modules) avec effet de Fresnel : le métal brille,
//     la peinture satinée accroche la lumière en incidence rasante ; les reflets sont assombris là où la lightmap est
//     sombre (un coin noir ne renvoie pas le ciel de la sonde) ;
//   - plus de dégradé ni de contour lumineux sur le décor (seul un très léger liseré reste sur les plongeurs, réglé par
//     matériau dans _SpecColor.a, pour qu'on les devine dans le noir par un hublot).
// Par matériau, dans _SpecColor (le CBUFFER du Simple Lit est conservé : SRP Batcher actif) :
//   r = métallique, g = lissé, a = liseré des plongeurs.
Shader "Abysses/Realistic"
{
    Properties
    {
        [MainTexture] _BaseMap("Base Map (RGB)", 2D) = "white" {}
        [MainColor]   _BaseColor("Base Color", Color) = (1, 1, 1, 1)
        _Cutoff("Alpha Clipping", Range(0.0, 1.0)) = 0.5
        _Smoothness("Smoothness", Range(0.0, 1.0)) = 0.2
        _SpecColor("Specular Color", Color) = (0, 0, 0, 0)
        _SpecGlossMap("Specular Map", 2D) = "white" {}
        _SmoothnessSource("Smoothness Source", Float) = 0.0
        _SpecularHighlights("Specular Highlights", Float) = 0.0
        [HideInInspector] _BumpScale("Scale", Float) = 1.0
        [NoScaleOffset] _BumpMap("Normal Map", 2D) = "bump" {}
        [HDR] _EmissionColor("Emission Color", Color) = (0,0,0)
        [NoScaleOffset]_EmissionMap("Emission Map", 2D) = "white" {}

        _Surface("__surface", Float) = 0.0
        _Blend("__blend", Float) = 0.0
        _Cull("__cull", Float) = 2.0
        [ToggleUI] _AlphaClip("__clip", Float) = 0.0
        [HideInInspector] _SrcBlend("__src", Float) = 1.0
        [HideInInspector] _DstBlend("__dst", Float) = 0.0
        [HideInInspector] _SrcBlendAlpha("__srcA", Float) = 1.0
        [HideInInspector] _DstBlendAlpha("__dstA", Float) = 0.0
        [HideInInspector] _ZWrite("__zw", Float) = 1.0
        [HideInInspector] _BlendModePreserveSpecular("_BlendModePreserveSpecular", Float) = 1.0
        [HideInInspector] _AlphaToMask("__alphaToMask", Float) = 0.0
        [HideInInspector] _AddPrecomputedVelocity("_AddPrecomputedVelocity", Float) = 0.0
        [HideInInspector] _XRMotionVectorsPass("_XRMotionVectorsPass", Float) = 1.0
        [ToggleUI] _ReceiveShadows("Receive Shadows", Float) = 1.0
        _QueueOffset("Queue offset", Float) = 0.0

        [HideInInspector] _MainTex("BaseMap", 2D) = "white" {}
        [HideInInspector] _Color("Base Color", Color) = (1, 1, 1, 1)
        [HideInInspector] _Shininess("Smoothness", Float) = 0.0
        [HideInInspector] _GlossinessSource("GlossinessSource", Float) = 0.0
        [HideInInspector] _SpecSource("SpecularHighlights", Float) = 0.0
        [HideInInspector][NoScaleOffset]unity_Lightmaps("unity_Lightmaps", 2DArray) = "" {}
        [HideInInspector][NoScaleOffset]unity_LightmapsInd("unity_LightmapsInd", 2DArray) = "" {}
        [HideInInspector][NoScaleOffset]unity_ShadowMasks("unity_ShadowMasks", 2DArray) = "" {}
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "UniversalMaterialType" = "SimpleLit"
            "IgnoreProjector" = "True"
        }
        LOD 300

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            Blend[_SrcBlend][_DstBlend], [_SrcBlendAlpha][_DstBlendAlpha]
            ZWrite[_ZWrite]
            Cull[_Cull]
            AlphaToMask[_AlphaToMask]

            HLSLPROGRAM
            #pragma target 2.0

            #pragma vertex LitPassVertexSimple
            #pragma fragment RealisticFragment

            #pragma shader_feature_local_fragment _EMISSION
            #pragma shader_feature_local _NORMALMAP
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma shader_feature_local _RECEIVE_SHADOWS_OFF
            #pragma shader_feature_local_fragment _ALPHATEST_ON

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ EVALUATE_SH_MIXED EVALUATE_SH_VERTEX
            #pragma multi_compile _ LIGHTMAP_SHADOW_MIXING
            #pragma multi_compile _ SHADOWS_SHADOWMASK
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _SCREEN_SPACE_IRRADIANCE
            #pragma multi_compile_fragment _ _DBUFFER_MRT1 _DBUFFER_MRT2 _DBUFFER_MRT3
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #include_with_pragmas "Packages/com.unity.render-pipelines.core/ShaderLibrary/FoveatedRenderingKeywords.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ProbeVolumeVariants.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"

            #pragma multi_compile _ DIRLIGHTMAP_COMBINED
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile_fragment _ LIGHTMAP_BICUBIC_SAMPLING
            #pragma multi_compile_fragment _ REFLECTION_PROBE_ROTATION
            #pragma multi_compile _ DYNAMICLIGHTMAP_ON
            #pragma multi_compile _ USE_LEGACY_LIGHTMAPS
            #pragma multi_compile_fragment _ DEBUG_DISPLAY
            #pragma multi_compile _ LOD_FADE_CROSSFADE

            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"

            #define BUMP_SCALE_NOT_SUPPORTED 1

            // Lumière d'appoint de l'étage (AbyssPalette.fill, posée par AbyssStyle) : hors CBUFFER, commune à tous les matériaux.
            half4 _AbyssFill;

            #include "Packages/com.unity.render-pipelines.universal/Shaders/SimpleLitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/SimpleLitForwardPass.hlsl"

            void RealisticFragment(
                Varyings input
                , out half4 outColor : SV_Target0
            #ifdef _WRITE_RENDERING_LAYERS
                , out uint outRenderingLayers : SV_Target1
            #endif
            )
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                SurfaceData surfaceData;
                InitializeSimpleLitSurfaceData(input.uv, surfaceData);
                half metallic = saturate(_SpecColor.r);
                half smoothness = saturate(_SpecColor.g);
                half3 albedo = surfaceData.albedo;
                // Un métal ne diffuse presque pas : sa couleur passe dans les reflets (on garde un peu de diffus,
                // sinon les lightmaps n'éclaireraient plus du tout les tôles peu exposées aux sondes).
                surfaceData.albedo = albedo * (1.0h - 0.7h * metallic);
                surfaceData.specular = half3(0.0h, 0.0h, 0.0h);

            #ifdef LOD_FADE_CROSSFADE
                LODFadeCrossFade(input.positionCS);
            #endif

                InputData inputData;
                InitializeInputData(input, surfaceData.normalTS, inputData);
                SETUP_DEBUG_TEXTURE_DATA(inputData, UNDO_TRANSFORM_TEX(input.uv, _BaseMap));
                InitializeBakedGIData(input, inputData);

                half4 color = UniversalFragmentBlinnPhong(inputData, surfaceData);

                // Lumière d'appoint : un peu plus sur ce qui regarde vers le haut. Sans elle, les zones que la lightmap laisse à zéro
                // tombaient au noir complet (illisible, et pire encore sur l'écran LCD du Quest 2). Renforcée sur les plongeurs,
                // qui gardent ainsi du volume dans le noir au lieu d'un aplat de couleur émissive.
                color.rgb += surfaceData.albedo * _AbyssFill.rgb * ((0.7h + 0.3h * inputData.normalWS.y) * (1.0h + 2.5h * _SpecColor.a));

                // Reflets de l'environnement (sonde de réflexion), Fresnel de Schlick simplifié comme dans le Lit d'URP.
                half3 n = inputData.normalWS;
                half3 v = inputData.viewDirectionWS;
                half nv = saturate(dot(n, v));
                half perceptualRoughness = 1.0h - smoothness;
                half roughness = max(perceptualRoughness * perceptualRoughness, 0.0078125h);
                half3 f0 = lerp(half3(0.04h, 0.04h, 0.04h), albedo, metallic);
                half reflectivity = max(max(f0.r, f0.g), f0.b);
                half grazing = saturate(smoothness + reflectivity);
                half fresnel = Pow4(1.0h - nv);
                half3 envSpecular = lerp(f0, half3(grazing, grazing, grazing), fresnel) / (roughness * roughness + 1.0h);
                // Occlusion spéculaire tirée de la lumière bakée : là où il fait sombre, la sonde ne doit pas « briller ».
                half bakedLuma = Luminance(inputData.bakedGI);
                half specOcclusion = saturate(bakedLuma * 2.5h + 0.08h);
                half3 reflection = GlossyEnvironmentReflection(reflect(-v, n), inputData.positionWS, perceptualRoughness,
                    specOcclusion, inputData.normalizedScreenSpaceUV);
                color.rgb += reflection * envSpecular;

                // Très léger liseré (plongeurs seulement, _SpecColor.a), atténué avec la distance.
                half rim = Pow4(1.0h - nv) * _SpecColor.a;
                float distance = length(GetCameraPositionWS() - inputData.positionWS);
                color.rgb += rim * saturate(2.0 / max(distance, 0.001)) * half3(0.35h, 0.6h, 0.7h) * 0.35h;

                color.rgb = MixFog(color.rgb, inputData.fogCoord);
                color.a = 1.0h;
                outColor = color;

            #ifdef _WRITE_RENDERING_LAYERS
                outRenderingLayers = EncodeMeshRenderingLayer();
            #endif
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Simple Lit/SHADOWCASTER"
        UsePass "Universal Render Pipeline/Simple Lit/DEPTHONLY"
        UsePass "Universal Render Pipeline/Simple Lit/DEPTHNORMALS"
        UsePass "Universal Render Pipeline/Simple Lit/META"
        UsePass "Universal Render Pipeline/Simple Lit/MOTIONVECTORS"
        UsePass "Universal Render Pipeline/Simple Lit/XRMOTIONVECTORS"
    }

    Fallback "Hidden/Universal Render Pipeline/FallbackError"
}
