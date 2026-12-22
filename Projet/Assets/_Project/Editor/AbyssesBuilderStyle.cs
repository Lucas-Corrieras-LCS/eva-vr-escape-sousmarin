using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Abysses.Core;
using Abysses.Level;

namespace Abysses.EditorTools
{
    /// <summary>
    /// Générateur, partie « direction artistique ». Depuis le 2026-12-17 : rendu réaliste (shader Abysses/Realistic,
    /// textures complètes, normal maps, reflets des sondes) à la place de l'« illustration » à aplats et contours lumineux.
    /// - Matériaux de décor et de personnages passés sur le shader Abysses/Realistic (voir <see cref="Stylize"/>).
    /// - Une palette sombre par étage (bleu-vert, rouge sourd, vert d'eau, violet bioluminescent) : seuls les éléments
    ///   importants brillent.
    /// - « Faux bloom » : halos additifs tournés vers le joueur autour des lampes (aucun post-traitement).
    /// - Rayons de lumière qui entrent par les hublots sur l'océan.
    /// Tout est appliqué en une passe à la sauvegarde de chaque étage (voir <see cref="SaveScene"/>).
    /// </summary>
    public static partial class AbyssesBuilder
    {
        const string StylizedShader = "Abysses/Stylized";

        static Material styleVisor, styleBeam;
        static readonly Dictionary<Color, Material> haloMaterials = new Dictionary<Color, Material>();

        // Palettes : teinte au sol / au plafond, contour lumineux. Pleine lumière dans la bande des énigmes (gradientRange,
        // 0,8 à 1,9 m) : l'ambiance sombre vient du sol, du plafond, du brouillard et des fonds, jamais de la zone de jeu.
        static readonly AbyssPalette[] FloorPalettes =
        {
            // Étage 1 — Habitat : bleu-vert profond, contours cyan.
            new AbyssPalette { low = new Color(0.55f, 0.63f, 0.72f), high = new Color(0.8f, 0.88f, 0.95f), rim = new Color(0.3f, 0.85f, 1f),
                rimStrength = 0.55f, grain = 0.7f, gradientRange = new Vector2(0.8f, 1.9f), rimPower = 3f, fill = new Color(0.31f, 0.36f, 0.42f) },
            // Étage 2 — Laboratoires : rouge sourd, contours orangés.
            new AbyssPalette { low = new Color(0.6f, 0.47f, 0.46f), high = new Color(0.85f, 0.76f, 0.74f), rim = new Color(1f, 0.42f, 0.28f),
                rimStrength = 0.45f, grain = 0.7f, gradientRange = new Vector2(0.8f, 1.9f), rimPower = 3f, fill = new Color(0.4f, 0.34f, 0.33f) },
            // Étage 3 — Ballasts : vert d'eau, contours turquoise.
            new AbyssPalette { low = new Color(0.5f, 0.63f, 0.64f), high = new Color(0.8f, 0.9f, 0.88f), rim = new Color(0.3f, 1f, 0.82f),
                rimStrength = 0.5f, grain = 0.7f, gradientRange = new Vector2(0.8f, 1.9f), rimPower = 3f, fill = new Color(0.31f, 0.38f, 0.39f) },
            // Étage 4 — Cœur : presque noir, bioluminescence violette et cyan.
            new AbyssPalette { low = new Color(0.42f, 0.38f, 0.62f), high = new Color(0.72f, 0.75f, 0.94f), rim = new Color(0.75f, 0.35f, 1f),
                rimStrength = 0.65f, grain = 0.65f, gradientRange = new Vector2(0.8f, 1.9f), rimPower = 2.6f, fill = new Color(0.31f, 0.36f, 0.45f) },
        };

        static readonly Color[] ShaftColors =
        {
            new Color(0.35f, 0.8f, 1f, 0.06f), new Color(1f, 0.45f, 0.3f, 0.04f), new Color(0.35f, 1f, 0.85f, 0.05f), new Color(0.6f, 0.4f, 1f, 0.05f),
        };

        // ------------------------------------------------------------------ Matériaux

        const string RealisticShader = "Abysses/Realistic";

        /// <summary>
        /// Passe un matériau Lit sur le shader réaliste allégé (Abysses/Realistic) en gardant tout ce que le Lit portait :
        /// couleur, texture, normal map, lissé, métallique, émission. (Avant : shader « illustration », aplats et contours
        /// lumineux, jugé trop cartoon au casque.) Le paramètre <paramref name="color"/> de l'ancienne DA est ignoré.
        /// </summary>
        /// <param name="rim">≥ 1 : plongeurs (léger liseré pour les deviner dans le noir) ; sinon aucun.</param>
        static void Stylize(Material material, Color color, float rim = 0.3f)
        {
            if (material == null) return;
            Shader shader = Shader.Find(RealisticShader);
            if (shader == null)
            {
                Debug.LogError("[Abysses] Shader " + RealisticShader + " introuvable.");
                return;
            }
            float metallic = material.HasProperty("_Metallic") ? material.GetFloat("_Metallic")
                : material.HasProperty("_SpecColor") ? material.GetColor("_SpecColor").r : 0f;
            bool emissive = material.IsKeywordEnabled("_EMISSION");
            Color emission = material.HasProperty("_EmissionColor") ? material.GetColor("_EmissionColor") : Color.black;
            Texture normal = material.HasProperty("_BumpMap") ? material.GetTexture("_BumpMap") : null;
            material.shader = shader;
            float smoothness = material.HasProperty("_Smoothness") ? material.GetFloat("_Smoothness") : 0.4f;
            // Données du shader réaliste : r = métallique, g = lissé, a = liseré (plongeurs seulement).
            material.SetColor("_SpecColor", new Color(metallic, smoothness, 0f, rim >= 1f ? 0.6f : 0f));
            foreach (string keyword in new[] { "_METALLICSPECGLOSSMAP", "_SPECULAR_SETUP", "_SPECULAR_COLOR", "_SPECGLOSSMAP" })
                material.DisableKeyword(keyword);
            if (normal != null) material.EnableKeyword("_NORMALMAP");
            else material.DisableKeyword("_NORMALMAP");
            if (emissive)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", emission);
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
            }
            EditorUtility.SetDirty(material);
        }

        static void StylizeMaterials(Mats m)
        {
            // Décor : aplats doux et sombres (contour discret), accents de couleur francs sur les objets (contour marqué).
            Stylize(m.Hull, new Color(0.32f, 0.4f, 0.48f), 0.2f);
            Stylize(m.HullDark, new Color(0.12f, 0.15f, 0.2f), 0.25f);
            Stylize(m.CabinHull, new Color(0.32f, 0.4f, 0.48f), 0.2f);
            Stylize(m.Ceiling, new Color(0.16f, 0.2f, 0.26f), 0.1f);
            Stylize(m.Floor, new Color(0.2f, 0.26f, 0.32f), 0.1f);
            Stylize(m.HullLab, new Color(0.46f, 0.42f, 0.4f), 0.2f);
            Stylize(m.LabTile, new Color(0.5f, 0.58f, 0.6f), 0.15f);
            Stylize(m.Locker, new Color(0.22f, 0.42f, 0.52f), 0.55f);
            Stylize(m.Panel, new Color(0.24f, 0.29f, 0.35f), 0.55f);
            Stylize(m.Frame, new Color(0.07f, 0.09f, 0.12f), 0.5f);
            Stylize(m.Crate, new Color(0.5f, 0.38f, 0.26f), 0.6f);
            Stylize(m.Key, new Color(0.07f, 0.08f, 0.1f), 0.5f);
            Stylize(m.Rubber, new Color(0.035f, 0.04f, 0.055f), 0.5f);
            Stylize(m.Pipe, new Color(0.28f, 0.32f, 0.36f), 0.6f);
            Stylize(m.PipeGrey, new Color(0.34f, 0.4f, 0.45f), 0.6f);
            Stylize(m.PipeYellow, new Color(0.95f, 0.66f, 0.12f), 0.6f);
            Stylize(m.PipeRed, new Color(0.62f, 0.1f, 0.08f), 0.6f);
            Stylize(m.PipeOxide, new Color(0.36f, 0.12f, 0.09f), 0.25f);
            Stylize(m.Brass, new Color(0.88f, 0.62f, 0.3f), 0.8f);

            // Personnages : combinaison bleu nuit, lisse, que le contour lumineux détache du fond ; peinture du joueur lumineuse.
            Stylize(m.Suit, new Color(0.08f, 0.1f, 0.16f), 1f);
            for (int i = 0; i < m.AvatarPaint.Length; i++)
            {
                Stylize(m.AvatarPaint[i], QuadrantColors[i], 1f);
                m.AvatarPaint[i].EnableKeyword("_EMISSION");
                // Une simple veilleuse : la forme vient de la lumière d'appoint du shader (à 0,38, tout le scaphandre était un aplat).
                m.AvatarPaint[i].SetColor("_EmissionColor", QuadrantColors[i] * 0.1f);
                EditorUtility.SetDirty(m.AvatarPaint[i]);
            }
            // Surface : îles, rochers, phare dans le même style doux (aplats, contour lumineux chaud).
            Stylize(sandMaterial, new Color(0.9f, 0.8f, 0.6f), 0.35f);
            Stylize(grassMaterial, new Color(0.25f, 0.5f, 0.3f), 0.4f);
            Stylize(rockMaterial, new Color(0.4f, 0.4f, 0.45f), 0.4f);
            Stylize(palmLeaf, new Color(0.22f, 0.55f, 0.25f), 0.6f);
            Stylize(palmTrunk, new Color(0.48f, 0.34f, 0.22f), 0.5f);
            Stylize(whitePaint, new Color(0.92f, 0.92f, 0.9f), 0.5f);

            // Visière en verre sombre, à peine éclairée de l'intérieur : ce sont les reflets qui la font lire.
            styleVisor = Lit("M_VisorGlow", new Color(0.02f, 0.05f, 0.07f), 0f, 0.9f, new Color(0.2f, 0.65f, 0.75f) * 0.07f);
            // Faisceau de la lampe frontale (additif, très léger), visible par les coéquipiers.
            // Shader dédié : le faisceau s'estompe sur ses bords et disparaît à moins d'un mètre de l'œil (voir AbyssesBeam.shader).
            styleBeam = GetOrCreate("M_HeadlampBeam", "Abysses/Beam");
            styleBeam.SetColor("_BaseColor", new Color(1f, 0.9f, 0.7f, 0.09f));
            styleBeam.SetTexture("_BaseMap", fx.ShaftGradient);
            styleBeam.SetFloat("_NearFade", 1f);
            styleBeam.SetFloat("_EdgePower", 1.5f);
            styleBeam.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(styleBeam);
        }

        // ------------------------------------------------------------------ Passe d'étage

        /// <summary>Palette, halos et rayons d'un étage, juste avant sa sauvegarde.</summary>
        static void StyleFloor(Scene scene, int floorIndex)
        {
            Transform root = null;
            FloorAmbience ambience = null;
            foreach (GameObject go in scene.GetRootGameObjects())
            {
                ambience = go.GetComponentInChildren<FloorAmbience>(true);
                if (ambience != null)
                {
                    root = go.transform;
                    break;
                }
            }
            if (root == null) return;

            AbyssPalette palette = FloorPalettes[Mathf.Clamp(floorIndex, 0, FloorPalettes.Length - 1)];
            var so = new SerializedObject(ambience);
            SerializedProperty p = so.FindProperty("palette");
            p.FindPropertyRelative("low").colorValue = palette.low;
            p.FindPropertyRelative("high").colorValue = palette.high;
            p.FindPropertyRelative("rim").colorValue = palette.rim;
            p.FindPropertyRelative("rimStrength").floatValue = palette.rimStrength;
            p.FindPropertyRelative("grain").floatValue = palette.grain;
            p.FindPropertyRelative("gradientRange").vector2Value = palette.gradientRange;
            p.FindPropertyRelative("rimPower").floatValue = palette.rimPower;
            p.FindPropertyRelative("fill").colorValue = palette.fill;
            so.ApplyModifiedPropertiesWithoutUndo();

            // Halos « faux bloom » retirés : des quads tournés vers la tête qui « nagent » en stéréo et faisaient dessin animé.
            // Les rayons intérieurs sous les hublots faisaient de grands triangles plats vus de biais : retirés.
            // La lumière qui tombe dans l'eau est désormais dehors (voir OceanLife).
        }

        /// <summary>
        /// Halos additifs autour des lampes (appliques, diffuseurs du plafond), toujours tournés vers le joueur.
        /// Étage 1 : les diffuseurs sont éteints pendant la panne, seules les appliques ont un halo.
        /// </summary>
        static void GlowHalos(Transform root, int floorIndex)
        {
            var halos = new List<Transform>();
            Transform group = new GameObject("Halos").transform;
            group.SetParent(root, false);
            foreach (Renderer source in root.GetComponentsInChildren<Renderer>(true))
            {
                bool bulb = source.name == "Ampoule";
                bool diffuser = source.name == "Diffuseur" && floorIndex != 0 && source.GetComponent<NeonFlicker>() == null;
                if (!bulb && !diffuser) continue;
                Material material = source.sharedMaterial;
                Color glow = material != null && material.HasProperty("_EmissionColor") ? material.GetColor("_EmissionColor") : Color.white;
                float peak = Mathf.Max(glow.r, Mathf.Max(glow.g, glow.b));
                if (peak <= 0.01f) continue;
                glow /= peak;
                if (bulb) halos.Add(Halo(group, source.bounds.center, 0.55f, glow, 0.35f));
                else
                {
                    // Diffuseur long : deux halos le long de la réglette, légèrement sous le plafond.
                    Bounds b = source.bounds;
                    Vector3 axis = b.size.x > b.size.z ? Vector3.right : Vector3.forward;
                    float half = Mathf.Max(b.size.x, b.size.z) * 0.3f;
                    foreach (float s in new[] { -1f, 1f })
                        halos.Add(Halo(group, b.center + axis * (s * half) + Vector3.down * 0.05f, 1.1f, glow, 0.22f));
                }
            }
            if (halos.Count == 0)
            {
                Object.DestroyImmediate(group.gameObject);
                return;
            }
            var billboards = group.gameObject.AddComponent<HaloBillboards>();
            var so = new SerializedObject(billboards);
            SetArray(so.FindProperty("halos"), halos.ToArray());
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static Transform Halo(Transform parent, Vector3 position, float size, Color color, float alpha)
        {
            color.a = alpha;
            if (!haloMaterials.TryGetValue(color, out Material material) || material == null)
            {
                string name = string.Format(System.Globalization.CultureInfo.InvariantCulture, "M_Halo_{0:0.00}_{1:0.00}_{2:0.00}_{3:0.00}", color.r, color.g, color.b, color.a);
                material = Additive(name, "Universal Render Pipeline/Particles/Unlit", color, fx.Dot);
                haloMaterials[color] = material;
            }
            GameObject quad = Prim(PrimitiveType.Quad, "Halo", parent, position, Quaternion.identity, Vector3.one * size, material, false);
            var renderer = quad.GetComponent<Renderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            return quad.transform;
        }

        /// <summary>Rayons de lumière qui entrent par les hublots sur l'océan et tombent vers le sol du module.</summary>
        static void WindowShafts(Transform root, int floorIndex)
        {
            Color color = ShaftColors[Mathf.Clamp(floorIndex, 0, ShaftColors.Length - 1)];
            Material material = Additive("M_WindowShaft_" + floorIndex, "Universal Render Pipeline/Unlit", color, fx.ShaftGradient);
            Transform group = new GameObject("Rayons_Hublots").transform;
            group.SetParent(root, false);
            for (int q = 0; q < PlayArea.QuadrantCount; q++)
            {
                var mod = new Module(q);
                foreach (float x in OceanWindowX)
                {
                    Vector3 window = mod.P(x, 1.75f, mod.Vz * 3.9f);
                    // Le cône du kit s'ouvre vers -Y : on le couche vers l'intérieur du module, incliné vers le sol.
                    // Très incliné : le rayon tombe au sol près du hublot sans traverser la pièce (ni la tête du joueur).
                    Vector3 inward = new Vector3(0f, -1.1f, -mod.Vz).normalized;
                    GameObject shaft = AbyssesArt.MeshObject("Rayon", group, fx.ShaftCone, window, Quaternion.FromToRotation(Vector3.down, inward),
                        new Vector3(0.65f, 1.9f, 0.55f), material);
                    var renderer = shaft.GetComponent<Renderer>();
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                    renderer.receiveShadows = false;
                    renderer.lightProbeUsage = LightProbeUsage.Off;
                }
            }
        }
    }
}
