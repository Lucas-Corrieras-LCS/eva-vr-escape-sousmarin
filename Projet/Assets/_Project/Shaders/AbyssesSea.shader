// Mer de la surface, pour le Quest 2 : une seule passe, une lumière (le soleil), deux lectures de normal map.
// - Houle : deux ondes sinus calculées par sommet sur une grille resserrée autour de la plateforme, amorties au loin.
// - Couleur : bleu profond sous les pieds, teinte du ciel en incidence rasante (Fresnel), comme une illustration.
// - Scintillement : reflet spéculaire serré du soleil sur les vaguelettes.
// SurfaceWorld fait défiler les vaguelettes par _BaseMap_ST (bloc de propriétés).
Shader "Abysses/Sea"
{
    Properties
    {
        _BaseMap("Inutilisée (défilement)", 2D) = "white" {}
        _BumpMap("Vaguelettes", 2D) = "bump" {}
        _BumpScale("Force des vaguelettes", Float) = 0.6
        _DeepColor("Eau profonde", Color) = (0.03, 0.2, 0.29, 1)
        _SkyColor("Reflet du ciel", Color) = (0.55, 0.78, 0.9, 1)
        _FresnelPower("Fresnel", Float) = 4
        _GlintColor("Scintillement", Color) = (1, 0.95, 0.8, 1)
        _GlintPower("Finesse du scintillement", Float) = 220
        _GlintStrength("Force du scintillement", Float) = 3
        _SwellHeight("Hauteur de houle (m)", Float) = 0.14
        _SwellLength("Longueur de houle (m)", Float) = 9
        _SwellSpeed("Vitesse de houle", Float) = 0.9
        _SwellFade("Distance d'amortissement (m)", Float) = 60
        _Cull("Faces", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BumpMap);
            SAMPLER(sampler_BumpMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _BumpMap_ST;
                half _BumpScale;
                half4 _DeepColor;
                half4 _SkyColor;
                half _FresnelPower;
                half4 _GlintColor;
                half _GlintPower;
                half _GlintStrength;
                float _SwellHeight;
                float _SwellLength;
                float _SwellSpeed;
                float _SwellFade;
                half _Cull;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half3 swellNormal : TEXCOORD2;
                half fogFactor : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float t = _Time.y * _SwellSpeed;
                float k = 6.2831853 / max(_SwellLength, 0.5);
                float2 d1 = float2(0.8, 0.6), d2 = float2(-0.45, 0.89);
                float p1 = dot(d1, positionWS.xz) * k + t;
                float p2 = dot(d2, positionWS.xz) * k * 1.7 + t * 1.3;
                // Amortie au loin : la grille s'y élargit, et une houle sous-échantillonnée scintillerait.
                float fade = saturate(1.0 - distance(positionWS.xz, GetCameraPositionWS().xz) / max(_SwellFade, 1.0));
                float amplitude = _SwellHeight * fade;
                positionWS.y += amplitude * (sin(p1) + 0.45 * sin(p2));
                float2 slope = amplitude * (k * cos(p1) * d1 + 0.45 * k * 1.7 * cos(p2) * d2);
                output.swellNormal = normalize(half3(-slope.x, 1.0, -slope.y));

                output.positionWS = positionWS;
                output.positionCS = TransformWorldToHClip(positionWS);
                float2 uv = input.uv * _BaseMap_ST.xy + _BaseMap_ST.zw;
                // Seconde couche de vaguelettes, plus large, qui défile en sens inverse : le motif ne se répète plus.
                output.uv = float4(uv, input.uv * _BaseMap_ST.xy * 0.37 - _BaseMap_ST.zw * 0.6);
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input, half facing : VFACE) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half3 n1 = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, input.uv.xy), _BumpScale);
                half3 n2 = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, input.uv.zw), _BumpScale);
                half2 ripple = n1.xy + n2.xy;
                half3 normalWS = normalize(input.swellNormal + half3(ripple.x, 0.0, ripple.y));

                float3 toEye = GetCameraPositionWS() - input.positionWS;
                half3 viewWS = normalize(toEye);
                Light sun = GetMainLight();

                half3 color;
                if (facing < 0)
                {
                    // Vue d'en dessous pendant la plongée : surface lumineuse et trouble.
                    color = lerp(_DeepColor.rgb, _SkyColor.rgb, 0.45);
                }
                else
                {
                    half fresnel = pow(1.0 - saturate(dot(normalWS, viewWS)), _FresnelPower);
                    half light = 0.75 + 0.25 * saturate(dot(normalWS, sun.direction));
                    color = lerp(_DeepColor.rgb * light, _SkyColor.rgb, fresnel);
                    half glint = pow(saturate(dot(reflect(-viewWS, normalWS), sun.direction)), _GlintPower);
                    color += _GlintColor.rgb * sun.color * glint * _GlintStrength;
                }
                color = MixFog(color, input.fogFactor);
                return half4(color, 1.0);
            }
            ENDHLSL
        }
    }
}
