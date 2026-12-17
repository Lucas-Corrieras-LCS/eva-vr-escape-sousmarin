// Faisceau de lampe frontale (additif, non éclairé) pour le Quest 2.
// Deux fondus pour qu'il ne soit plus un grand coin plat vu de près :
// - bords : l'intensité suit l'angle entre la surface du cône et le regard (le cône s'estompe sur sa silhouette) ;
// - proximité : il disparaît quand l'œil est à moins de _NearFade mètres (coéquipier face à face, sa propre lampe).
// Tout est calculé par sommet : coût négligeable.
Shader "Abysses/Beam"
{
    Properties
    {
        _BaseMap("Dégradé (le long du faisceau)", 2D) = "white" {}
        _BaseColor("Couleur (alpha = intensité)", Color) = (1, 0.9, 0.7, 0.07)
        _NearFade("Fondu de proximité (m)", Float) = 1.0
        _EdgePower("Douceur des bords", Float) = 1.5
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _NearFade;
                half _EdgePower;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half fade : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = normalize(TransformObjectToWorldNormal(input.normalOS));
                float3 toEye = GetCameraPositionWS() - positionWS;
                float distance = length(toEye);
                half facing = abs(dot(normalWS, toEye / max(distance, 1e-4)));
                half edge = pow(facing, _EdgePower);
                half near = saturate((distance - 0.2h) / max(_NearFade, 0.01h));

                output.positionCS = TransformWorldToHClip(positionWS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.fade = edge * near;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half4 texel = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                half4 color = texel * _BaseColor;
                color.a *= input.fade;
                return color;
            }
            ENDHLSL
        }
    }
}
