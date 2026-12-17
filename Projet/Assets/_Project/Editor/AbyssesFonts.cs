using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace Abysses.EditorTools
{
    /// <summary>
    /// Polices de la station HADAL-4 (licence SIL OFL, voir Fonts/*-OFL.txt) :
    /// Saira Stencil One pour les grands titres peints au pochoir (noms de modules, de salles),
    /// Barlow Condensed pour tout le reste (panneaux, consignes, écrans, menu), avec un vrai gras pour &lt;b&gt;.
    /// Atlas SDF statiques générés une fois ici : aucune rastérisation de glyphes en jeu sur le Quest.
    /// Les assets existants sont réutilisés tels quels (GUID stables : les scènes non reconstruites restent valides).
    /// </summary>
    public static class AbyssesFonts
    {
        const string Dir = "Assets/_Project/Fonts";

        /// <summary>Tous les caractères des textes du jeu (ASCII + français + ponctuation typographique).</summary>
        const string Charset =
            " !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~" +
            "ÀÂÄÆÇÈÉÊËÎÏÔÖŒÙÛÜŸàâäæçèéêëîïôöœùûüÿ«»°·×—–‘’“”•…→↔€";

        public static TMP_FontAsset Title { get; private set; }
        public static TMP_FontAsset Body { get; private set; }

        public static void Build()
        {
            if (!AssetDatabase.IsValidFolder(Dir)) AssetDatabase.CreateFolder("Assets/_Project", "Fonts");
            Title = Create("SairaStencilOne-Regular", 56);
            TMP_FontAsset bold = Create("BarlowCondensed-Bold", 64);
            Body = Create("BarlowCondensed-SemiBold", 64);
            // <b> utilise le vrai Barlow Bold plutôt qu'un faux gras (contours épaissis, flous à distance).
            TMP_FontWeightPair[] weights = Body.fontWeightTable;
            if (weights != null && weights.Length > 7 && weights[7].regularTypeface != bold)
            {
                // Le tableau renvoyé est celui de l'asset : on modifie l'entrée « 700 » sur place.
                weights[7].regularTypeface = bold;
                EditorUtility.SetDirty(Body);
                AssetDatabase.SaveAssets();
            }
        }

        /// <summary>
        /// Choisit la police selon la taille : au-delà d'un mètre de corps (texte 3D) ou de 64 pt (menu), c'est un titre.
        /// À appeler après avoir fixé fontSize.
        /// </summary>
        public static void Use(TMP_Text text, bool? title = null)
        {
            if (Title == null || Body == null) Build();
            bool isTitle = title ?? (text is TextMeshProUGUI ? text.fontSize >= 64f : text.fontSize >= 1f);
            text.font = isTitle ? Title : Body;
        }

        static TMP_FontAsset Create(string file, int samplingSize)
        {
            string path = Dir + "/" + file + " SDF.asset";
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            if (existing != null) return existing;

            var font = AssetDatabase.LoadAssetAtPath<Font>(Dir + "/" + file + ".ttf");
            if (font == null)
            {
                Debug.LogError("[Abysses] Police introuvable : " + Dir + "/" + file + ".ttf");
                return TMP_Settings.defaultFontAsset;
            }

            TMP_FontAsset asset = TMP_FontAsset.CreateFontAsset(font, samplingSize, 6, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, false);
            asset.name = file + " SDF";
            if (!asset.TryAddCharacters(Charset, out string missing) && !string.IsNullOrEmpty(missing))
                Debug.Log($"[Abysses] {file} : glyphes absents (police de secours LiberationSans) : {missing}");
            asset.atlasPopulationMode = AtlasPopulationMode.Static;
            // Symboles hors police (✔ ● ⌫…) : repli sur la police TMP par défaut.
            if (TMP_Settings.defaultFontAsset != null)
                asset.fallbackFontAssetTable = new List<TMP_FontAsset> { TMP_Settings.defaultFontAsset };

            AssetDatabase.CreateAsset(asset, path);
            Texture2D atlas = asset.atlasTexture;
            atlas.name = file + " Atlas";
            AssetDatabase.AddObjectToAsset(atlas, asset);
            Material material = asset.material;
            material.name = file + " Material";
            // Même shader que la police d'origine : SDF mobile, le moins coûteux sur le Quest.
            Shader mobile = Shader.Find("TextMeshPro/Mobile/Distance Field");
            if (mobile != null) material.shader = mobile;
            AssetDatabase.AddObjectToAsset(material, asset);
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            return asset;
        }
    }
}
