// Ciel de la surface, pour le Quest 2 : un seul dôme opaque remplace le fond uni, le disque et le halo du soleil et les
// quatre-vingts sphères blanches qui servaient de nuages.
// - Dégradé du zénith à l'horizon (l'horizon a la couleur du brouillard : la mer et les montagnes s'y fondent).
// - Soleil : disque net + halo large, dans l'axe de la lumière principale.
// - Nuages : une texture de bruit raccordable, projetée sur un plan en altitude ; la seconde lecture, décalée vers le
//   soleil, donne le côté éclairé et le côté à l'ombre.
// Dessiné après les objets opaques (file Geometry+450) : seuls les pixels de ciel visibles sont calculés.
Shader "Abysses/Sky"
{
    Properties
    {
        _CloudMap("Nuages (bruit raccordable)", 2D) = "black" {}
        _Zenith("Zénith", Color) = (0.13, 0.36, 0.68, 1)
        _Middle("Milieu", Color) = (0.36, 0.62, 0.86, 1)
        _Horizon("Horizon", Color) = (0.72, 0.83, 0.9, 1)
        _SunColor("Soleil", Color) = (1, 0.95, 0.82, 1)
        _CloudLight("Nuage au soleil", Color) = (1, 0.99, 0.96, 1)
        _CloudShade("Nuage à l'ombre", Color) = (0.62, 0.72, 0.82, 1)
        _CloudScale("Taille des nuages", Float) = 0.16
        _CloudCover("Seuil de couverture", Range(0, 1)) = 0.52
        _CloudSoftness("Douceur des bords", Range(0.01, 1)) = 0.22
        _CloudSpeed("Vitesse du vent", Float) = 0.0025
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+450" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_CloudMap);
            SAMPLER(sampler_CloudMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _CloudMap_ST;
                half4 _Zenith;
                half4 _Middle;
                half4 _Horizon;
                half4 _SunColor;
                half4 _CloudLight;
                half4 _CloudShade;
                float _CloudScale;
                half _CloudCover;
                half _CloudSoftness;
                float _CloudSpeed;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 direction : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(positionWS);
                output.direction = positionWS - GetCameraPositionWS();
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float3 dir = normalize(input.direction);
                half up = saturate(dir.y);
                float3 sun = GetMainLight().direction;

                half3 color = lerp(_Horizon.rgb, _Middle.rgb, smoothstep(0.0h, 0.28h, up));
                color = lerp(color, _Zenith.rgb, smoothstep(0.2h, 0.95h, up));

                // En float : près de 1, un half du Quest n'a qu'un pas de 0,0005, le disque et le halo sortiraient en anneaux.
                float toSun = saturate(dot(dir, sun));
                half disc = smoothstep(0.9990, 0.9994, toSun);
                half halo = pow(toSun, 350.0) * 0.55 + pow(toSun, 24.0) * 0.22;
                color += _SunColor.rgb * halo;

                // Plan de nuages : très étiré près de l'horizon, où il s'efface (moiré sinon).
                float2 uv = dir.xz / (dir.y + 0.12) * _CloudScale + _Time.y * float2(_CloudSpeed, _CloudSpeed * 0.4);
                half density = SAMPLE_TEXTURE2D(_CloudMap, sampler_CloudMap, uv).r;
                half towardSun = SAMPLE_TEXTURE2D(_CloudMap, sampler_CloudMap, uv + normalize(sun.xz) * 0.022).r;
                half cloud = smoothstep(_CloudCover, _CloudCover + _CloudSoftness, density);
                half lit = saturate(0.62h + (density - towardSun) * 3.2h - cloud * 0.12h);
                half3 cloudColor = lerp(_CloudShade.rgb, _CloudLight.rgb, lit) + _SunColor.rgb * halo * 0.4h;
                cloud *= smoothstep(0.05h, 0.2h, up) * 0.92h;

                color = lerp(color + _SunColor.rgb * disc, cloudColor, cloud);
                return half4(color, 1.0h);
            }
            ENDHLSL
        }
    }
}
