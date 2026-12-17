using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Abysses.Core;
using Abysses.UI;

namespace Abysses.EditorTools
{
    /// <summary>
    /// Générateur, partie « station habitée » : détails techniques posés le long des murs de chaque module, une fois tout
    /// l'étage construit (énigmes comprises). Retour des tests : le monde paraissait vide et trop propre.
    /// - Boîtiers électriques avec gaine, extincteurs, râteliers de bouteilles d'oxygène, manomètres, grilles de ventilation,
    ///   armoires de secours, interphones, signalétique de sécurité.
    /// - Placement automatique : chaque objet cherche une place libre le long des murs et refuse de chevaucher ce qui existe
    ///   déjà (énigmes, mobilier, hublots, sas, vitres) ; il ne dépasse jamais de plus de 30 cm du mur (zone de marche intacte).
    /// - Budget Quest 2 : toutes les pièces de l'étage sont fusionnées par matériau (un appel de rendu par matériau),
    ///   statiques et bakées ; seuls les textes de signalétique restent à part.
    /// Tirage reproductible (graine par étage et par module) : deux générations donnent le même décor.
    /// </summary>
    public static partial class AbyssesBuilder
    {
        struct DetailPart
        {
            public PrimitiveType Type;
            public Vector3 Position;
            public Vector3 Euler;
            public Vector3 Scale;
            public Material Material;
        }

        sealed class DetailProp
        {
            public string Name;
            /// <summary>Hauteur du repère de l'objet (le bas des pièces est à y local ≥ 0 pour les objets au sol).</summary>
            public float Height;
            /// <summary>Largeur occupée le long du mur (m).</summary>
            public float Width;
            public readonly List<DetailPart> Parts = new List<DetailPart>();
            /// <summary>Panneau : texte (FR, EN) et couleur, posé sur la plaque.</summary>
            public string SignFr, SignEn;
            public Color SignColor;
            public Vector3 SignPosition;
            public Vector2 SignBox;
            public float SignSize;

            public DetailProp Add(PrimitiveType type, Vector3 position, Vector3 scale, Material material, Vector3 euler = default)
            {
                Parts.Add(new DetailPart { Type = type, Position = position, Scale = scale, Material = material, Euler = euler });
                return this;
            }
        }

        static Mesh plainCube;
        static Mesh PlainCube => plainCube != null ? plainCube : plainCube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");

        static Material DetailMat(string name) => AssetDatabase.LoadAssetAtPath<Material>(MaterialDir + "/" + name + ".mat");

        /// <summary>Appelé à la sauvegarde de chaque étage (voir SaveScene).</summary>
        static void DressDetails(Scene scene, int floorIndex)
        {
            Transform root = null;
            foreach (GameObject go in scene.GetRootGameObjects())
                if (go.name.StartsWith("Etage", System.StringComparison.Ordinal)) root = go.transform;
            if (root == null) return;

            Material panel = DetailMat("M_Panel"), frame = DetailMat("M_Frame"), brass = DetailMat("M_Brass"), rubber = DetailMat("M_Rubber");
            Material red = DetailMat("M_Pipe_Red"), grey = DetailMat("M_Pipe_Grey"), hullDark = DetailMat("M_HullDark");
            Material amber = DetailMat("M_Status_Idle"), green = DetailMat("M_Status_Ok");
            Material white = Lit("M_Detail_White", new Color(0.86f, 0.87f, 0.85f), 0.05f, 0.45f);
            Material tank = Lit("M_Detail_TankGreen", new Color(0.16f, 0.3f, 0.2f), 0.35f, 0.5f);
            Stylize(white, Color.white, 0f);
            Stylize(tank, Color.white, 0f);
            if (panel == null || frame == null || brass == null || red == null || grey == null)
            {
                Debug.LogWarning("[Abysses] Détails : matériaux introuvables, passe ignorée.");
                return;
            }

            // ---------- Catalogue (repère : origine sur la face du mur, +Z vers la pièce, +X le long du mur, +Y vers le haut)
            DetailProp ElectricalBox() => new DetailProp { Name = "Boitier", Height = 1.62f, Width = 0.5f }
                .Add(PrimitiveType.Cube, new Vector3(0f, 0.25f, 0.07f), new Vector3(0.42f, 0.5f, 0.14f), panel)
                .Add(PrimitiveType.Cube, new Vector3(0f, 0.25f, 0.142f), new Vector3(0.012f, 0.46f, 0.006f), frame)
                .Add(PrimitiveType.Cube, new Vector3(0.12f, 0.27f, 0.15f), new Vector3(0.03f, 0.08f, 0.02f), rubber)
                .Add(PrimitiveType.Cylinder, new Vector3(-0.1f, 0.42f, 0.147f), new Vector3(0.022f, 0.004f, 0.022f), green, new Vector3(90f, 0f, 0f))
                .Add(PrimitiveType.Cylinder, new Vector3(0.1f, 0.915f, 0.05f), new Vector3(0.045f, 0.415f, 0.045f), grey)
                .Add(PrimitiveType.Cube, new Vector3(0.1f, 0.62f, 0.05f), new Vector3(0.07f, 0.03f, 0.07f), frame);

            DetailProp Extinguisher() => new DetailProp { Name = "Extincteur", Height = 0f, Width = 0.36f,
                SignFr = "EXTINCTEUR", SignEn = "FIRE EXTINGUISHER", SignColor = Color.white, SignPosition = new Vector3(0f, 1.27f, 0.016f), SignBox = new Vector2(0.3f, 0.08f), SignSize = 0.42f }
                .Add(PrimitiveType.Cube, new Vector3(0f, 0.62f, 0.01f), new Vector3(0.16f, 0.24f, 0.02f), frame)
                .Add(PrimitiveType.Cylinder, new Vector3(0f, 0.6f, 0.11f), new Vector3(0.16f, 0.25f, 0.16f), red)
                .Add(PrimitiveType.Sphere, new Vector3(0f, 0.85f, 0.11f), new Vector3(0.16f, 0.06f, 0.16f), red)
                .Add(PrimitiveType.Cube, new Vector3(0f, 0.93f, 0.11f), new Vector3(0.05f, 0.09f, 0.05f), frame)
                .Add(PrimitiveType.Cube, new Vector3(0.03f, 0.97f, 0.14f), new Vector3(0.1f, 0.015f, 0.025f), frame)
                .Add(PrimitiveType.Cylinder, new Vector3(-0.07f, 0.68f, 0.15f), new Vector3(0.018f, 0.2f, 0.018f), rubber, new Vector3(0f, 0f, 12f))
                .Add(PrimitiveType.Cube, new Vector3(0f, 1.27f, 0.006f), new Vector3(0.32f, 0.11f, 0.012f), red);

            DetailProp OxygenRack() => new DetailProp { Name = "Bouteilles_O2", Height = 0f, Width = 0.8f,
                SignFr = "O2 — NE PAS GRAISSER", SignEn = "O2 — DO NOT GREASE", SignColor = new Color(0.08f, 0.1f, 0.1f), SignPosition = new Vector3(0f, 1.62f, 0.016f), SignBox = new Vector2(0.5f, 0.08f), SignSize = 0.36f }
                .Add(PrimitiveType.Cube, new Vector3(0f, 1.0f, 0.03f), new Vector3(0.78f, 0.05f, 0.06f), frame)
                .Add(PrimitiveType.Cube, new Vector3(0f, 0.04f, 0.15f), new Vector3(0.78f, 0.08f, 0.28f), frame)
                .Add(PrimitiveType.Cube, new Vector3(0f, 1.62f, 0.006f), new Vector3(0.52f, 0.1f, 0.012f), white)
                .Add(PrimitiveType.Cylinder, new Vector3(-0.25f, 0.69f, 0.14f), new Vector3(0.22f, 0.6f, 0.22f), tank)
                .Add(PrimitiveType.Cylinder, new Vector3(0f, 0.69f, 0.14f), new Vector3(0.22f, 0.6f, 0.22f), tank)
                .Add(PrimitiveType.Cylinder, new Vector3(0.25f, 0.69f, 0.14f), new Vector3(0.22f, 0.6f, 0.22f), tank)
                .Add(PrimitiveType.Sphere, new Vector3(-0.25f, 1.29f, 0.14f), new Vector3(0.22f, 0.12f, 0.22f), tank)
                .Add(PrimitiveType.Sphere, new Vector3(0f, 1.29f, 0.14f), new Vector3(0.22f, 0.12f, 0.22f), tank)
                .Add(PrimitiveType.Sphere, new Vector3(0.25f, 1.29f, 0.14f), new Vector3(0.22f, 0.12f, 0.22f), tank)
                .Add(PrimitiveType.Cylinder, new Vector3(-0.25f, 1.38f, 0.14f), new Vector3(0.05f, 0.05f, 0.05f), brass)
                .Add(PrimitiveType.Cylinder, new Vector3(0f, 1.38f, 0.14f), new Vector3(0.05f, 0.05f, 0.05f), brass)
                .Add(PrimitiveType.Cylinder, new Vector3(0.25f, 1.38f, 0.14f), new Vector3(0.05f, 0.05f, 0.05f), brass)
                .Add(PrimitiveType.Cube, new Vector3(0f, 1.0f, 0.255f), new Vector3(0.8f, 0.04f, 0.015f), rubber);

            DetailProp Gauges() => new DetailProp { Name = "Manometres", Height = 1.32f, Width = 0.6f }
                .Add(PrimitiveType.Cube, new Vector3(0f, 0.15f, 0.015f), new Vector3(0.56f, 0.3f, 0.03f), frame)
                .Add(PrimitiveType.Cylinder, new Vector3(-0.14f, 0.15f, 0.05f), new Vector3(0.18f, 0.02f, 0.18f), brass, new Vector3(90f, 0f, 0f))
                .Add(PrimitiveType.Cylinder, new Vector3(-0.14f, 0.15f, 0.072f), new Vector3(0.15f, 0.004f, 0.15f), white, new Vector3(90f, 0f, 0f))
                .Add(PrimitiveType.Cube, new Vector3(-0.12f, 0.18f, 0.078f), new Vector3(0.008f, 0.06f, 0.004f), rubber, new Vector3(0f, 0f, -35f))
                .Add(PrimitiveType.Cylinder, new Vector3(0.14f, 0.15f, 0.05f), new Vector3(0.18f, 0.02f, 0.18f), brass, new Vector3(90f, 0f, 0f))
                .Add(PrimitiveType.Cylinder, new Vector3(0.14f, 0.15f, 0.072f), new Vector3(0.15f, 0.004f, 0.15f), white, new Vector3(90f, 0f, 0f))
                .Add(PrimitiveType.Cube, new Vector3(0.16f, 0.17f, 0.078f), new Vector3(0.008f, 0.06f, 0.004f), rubber, new Vector3(0f, 0f, 50f))
                .Add(PrimitiveType.Cylinder, new Vector3(0f, -0.15f, 0.06f), new Vector3(0.035f, 0.15f, 0.035f), grey)
                .Add(PrimitiveType.Cylinder, new Vector3(0f, 0.02f, 0.06f), new Vector3(0.05f, 0.04f, 0.05f), brass);

            // Grille haute (soufflage, sous les conduites) ou basse (reprise d'air, au ras du sol).
            DetailProp VentGrille(bool high) => new DetailProp { Name = "Ventilation", Height = high ? 2.12f : 0.1f, Width = 0.7f }
                .Add(PrimitiveType.Cube, new Vector3(0f, 0.17f, 0.025f), new Vector3(0.64f, 0.36f, 0.05f), hullDark)
                .Add(PrimitiveType.Cube, new Vector3(0f, 0.06f, 0.055f), new Vector3(0.58f, 0.025f, 0.02f), frame, new Vector3(-25f, 0f, 0f))
                .Add(PrimitiveType.Cube, new Vector3(0f, 0.13f, 0.055f), new Vector3(0.58f, 0.025f, 0.02f), frame, new Vector3(-25f, 0f, 0f))
                .Add(PrimitiveType.Cube, new Vector3(0f, 0.2f, 0.055f), new Vector3(0.58f, 0.025f, 0.02f), frame, new Vector3(-25f, 0f, 0f))
                .Add(PrimitiveType.Cube, new Vector3(0f, 0.27f, 0.055f), new Vector3(0.58f, 0.025f, 0.02f), frame, new Vector3(-25f, 0f, 0f));

            DetailProp FirstAid() => new DetailProp { Name = "Secours", Height = 1.42f, Width = 0.42f,
                SignFr = "PREMIERS SECOURS", SignEn = "FIRST AID", SignColor = new Color(0.08f, 0.1f, 0.1f), SignPosition = new Vector3(0f, 0.42f, 0.016f), SignBox = new Vector2(0.36f, 0.07f), SignSize = 0.3f }
                .Add(PrimitiveType.Cube, new Vector3(0f, 0.17f, 0.065f), new Vector3(0.36f, 0.34f, 0.13f), white)
                .Add(PrimitiveType.Cube, new Vector3(0f, 0.17f, 0.132f), new Vector3(0.14f, 0.04f, 0.006f), red)
                .Add(PrimitiveType.Cube, new Vector3(0f, 0.17f, 0.132f), new Vector3(0.04f, 0.14f, 0.006f), red)
                .Add(PrimitiveType.Cube, new Vector3(0.15f, 0.17f, 0.135f), new Vector3(0.015f, 0.08f, 0.012f), frame)
                .Add(PrimitiveType.Cube, new Vector3(0f, 0.42f, 0.006f), new Vector3(0.38f, 0.08f, 0.012f), white);

            DetailProp Intercom() => new DetailProp { Name = "Interphone", Height = 1.4f, Width = 0.26f }
                .Add(PrimitiveType.Cube, new Vector3(0f, 0.12f, 0.03f), new Vector3(0.18f, 0.26f, 0.06f), panel)
                .Add(PrimitiveType.Cylinder, new Vector3(0f, 0.17f, 0.062f), new Vector3(0.1f, 0.004f, 0.1f), rubber, new Vector3(90f, 0f, 0f))
                .Add(PrimitiveType.Cube, new Vector3(0f, 0.05f, 0.064f), new Vector3(0.06f, 0.03f, 0.01f), amber)
                .Add(PrimitiveType.Cylinder, new Vector3(0f, 0.6f, 0.03f), new Vector3(0.025f, 0.36f, 0.025f), grey);

            // Panneau lisible à 3 m : plaque de 90 × 22 cm, texte en gras de 9 cm de haut au plus.
            DetailProp Sign(string fr, string en, Material plate, Color ink) => new DetailProp { Name = "Panneau", Height = 1.95f, Width = 0.95f,
                SignFr = fr, SignEn = en, SignColor = ink, SignPosition = new Vector3(0f, 0.11f, 0.016f), SignBox = new Vector2(0.84f, 0.17f), SignSize = 0.9f }
                .Add(PrimitiveType.Cube, new Vector3(0f, 0.11f, 0.006f), new Vector3(0.9f, 0.22f, 0.012f), plate)
                .Add(PrimitiveType.Cube, new Vector3(0f, 0.11f, 0.003f), new Vector3(0.93f, 0.25f, 0.006f), frame);

            // Signalétique propre à l'étage.
            (string fr, string en)[] signs = floorIndex switch
            {
                0 => new[] { ("ISSUE DE SECOURS → CABINE", "EMERGENCY EXIT → CABIN"), ("PRESSION COQUE 21 BAR", "HULL PRESSURE 21 BAR"), ("FERMER LES SAS", "KEEP HATCHES CLOSED") },
                1 => new[] { ("RISQUE BIOLOGIQUE", "BIOHAZARD"), ("LUNETTES OBLIGATOIRES", "GOGGLES REQUIRED"), ("NE PAS BOIRE", "DO NOT DRINK") },
                2 => new[] { ("HAUTE PRESSION — 280 BAR", "HIGH PRESSURE — 280 BAR"), ("ZONE INONDABLE", "FLOOD ZONE"), ("COUPER LA POMPE AVANT INTERVENTION", "STOP PUMP BEFORE SERVICE") },
                _ => new[] { ("DANGER 6 600 V", "DANGER 6,600 V"), ("RAYONNEMENTS — ACCÈS RESTREINT", "RADIATION — RESTRICTED"), ("PORT DU DOSIMÈTRE OBLIGATOIRE", "DOSIMETER REQUIRED") },
            };
            Material signPlate = floorIndex == 3 || floorIndex == 2 ? DetailMat("M_Pipe_Yellow") : white;
            Color signInk = new Color(0.08f, 0.09f, 0.1f);

            Transform group = new GameObject("Details").transform;
            group.SetParent(root, false);

            // Obstacles : tout ce qui est rendu ou solide dans l'étage, sauf la coque pleine (on pose devant), le sol, le plafond,
            // les particules et le décor extérieur (océan, fonds : très étendu sur deux dimensions au moins). Les pièces longues
            // et fines (conduites, bandeaux, poutres, montants) restent des obstacles : un boîtier ne doit pas les traverser.
            var obstacles = new List<Bounds>();
            var obstacleNames = new List<string>();
            var floorPassable = new List<bool>();
            void Consider(Component c, Bounds b)
            {
                if (c.transform.IsChildOf(group) || c.name == "Floor" || c.name == "Ceiling" || IsHullPiece(c)) return;
                // Parements et moulures filantes plaqués au mur (soubassement, faïence, plinthe, chanfrein du plafond) : on pose
                // devant, comme dans une vraie coursive. Le liseré lumineux reste à éviter, sauf pour les objets posés au sol.
                if (IsWallTrim(c.name)) return;
                if (SecondLargest(b.size) > 3f) return;
                obstacles.Add(b);
                obstacleNames.Add(c.name);
                floorPassable.Add(c.name.StartsWith("Lisere", System.StringComparison.Ordinal));
            }
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
                if (!(r is ParticleSystemRenderer)) Consider(r, r.bounds);
            foreach (Collider c in root.GetComponentsInChildren<Collider>(true))
                if (!c.isTrigger) Consider(c, c.bounds);

            int placed = 0;
            var refused = new Dictionary<string, int>();
            var blockers = new Dictionary<string, int>();
            for (int q = 0; q < PlayArea.QuadrantCount; q++)
            {
                var random = new System.Random(1000 * (floorIndex + 1) + q);
                Transform module = new GameObject("Details_Q" + q).transform;
                module.SetParent(group, false);
                Rect rect = PlayArea.GetRect(q, PlayArea.WallInset);
                // Murs intérieurs : point de départ, direction le long du mur, normale vers la pièce, longueur.
                var walls = new List<(Vector3 start, Vector3 along, Vector3 inward, float length)>
                {
                    (new Vector3(rect.xMin, 0f, rect.yMin), Vector3.forward, Vector3.right, rect.height),
                    (new Vector3(rect.xMax, 0f, rect.yMax), Vector3.back, Vector3.left, rect.height),
                    (new Vector3(rect.xMax, 0f, rect.yMin), Vector3.left, Vector3.forward, rect.width),
                    (new Vector3(rect.xMin, 0f, rect.yMax), Vector3.right, Vector3.back, rect.width),
                };

                // Liste des objets voulus dans ce module (ordre mélangé, plusieurs essais de place pour chacun).
                var wanted = new List<DetailProp>
                {
                    ElectricalBox(), ElectricalBox(), Extinguisher(), OxygenRack(), Gauges(), Gauges(), VentGrille(true), VentGrille(false),
                    FirstAid(), Intercom(),
                };
                if (floorIndex == 2 || floorIndex == 3) wanted.Add(ElectricalBox());
                if (floorIndex == 2) wanted.Add(Gauges());
                for (int i = 0; i < 2; i++)
                {
                    (string fr, string en) text = signs[(q + i) % signs.Length];
                    wanted.Add(Sign(text.fr, text.en, signPlate, signInk));
                }
                Shuffle(wanted, random);

                var mine = new List<Bounds>();
                foreach (DetailProp prop in wanted)
                {
                    bool found = false;
                    for (int attempt = 0; attempt < 24; attempt++)
                    {
                        var wall = walls[random.Next(walls.Count)];
                        float margin = prop.Width * 0.5f + 0.35f;
                        if (wall.length < 2f * margin) continue;
                        float along = margin + (float)random.NextDouble() * (wall.length - 2f * margin);
                        Vector3 origin = wall.start + wall.along * along + Vector3.up * prop.Height;
                        Quaternion rotation = Quaternion.LookRotation(wall.inward, Vector3.up);
                        Bounds footprint = PropBounds(prop, origin, rotation);
                        footprint.Expand(0.06f);
                        int hit = FirstOverlap(footprint, obstacles, prop.Height < 0.5f ? floorPassable : null);
                        if (hit >= 0) blockers[obstacleNames[hit]] = blockers.TryGetValue(obstacleNames[hit], out int b) ? b + 1 : 1;
                        if (hit >= 0 || Overlaps(footprint, mine)) continue;
                        mine.Add(footprint);
                        BuildProp(prop, module, origin, rotation);
                        placed++;
                        found = true;
                        break;
                    }
                    if (!found) refused[prop.Name] = refused.TryGetValue(prop.Name, out int n) ? n + 1 : 1;
                }
            }
            // Une seule fusion pour tout l'étage : ~10 appels de rendu en tout (un par matériau), quelques milliers de sommets.
            CombineDetails(group, floorIndex);
            Debug.Log($"[Abysses] Détails de l'étage {floorIndex + 1} : {placed} objets posés le long des murs. Sans place : "
                + string.Join(", ", System.Linq.Enumerable.Select(System.Linq.Enumerable.Where(refused, kv => true), kv => kv.Key + " ×" + kv.Value))
                + ". Gênes : " + string.Join(", ", System.Linq.Enumerable.Take(System.Linq.Enumerable.Select(System.Linq.Enumerable.OrderByDescending(blockers, kv => kv.Value), kv => kv.Key + " ×" + kv.Value), 8)));
        }

        /// <summary>Morceau de coque pleine (mur, segment autour d'une ouverture) : on peut poser un objet devant.</summary>
        static bool IsHullPiece(Component c)
        {
            if (c.name != "Segment" && c.name != "Below" && c.name != "Above" && !c.name.StartsWith("Wall", System.StringComparison.Ordinal)) return false;
            var renderer = c.GetComponent<Renderer>();
            Material material = renderer != null ? renderer.sharedMaterial : null;
            return material == null || material.name.StartsWith("M_Hull", System.StringComparison.Ordinal);
        }

        static float SecondLargest(Vector3 v)
        {
            float a = Mathf.Abs(v.x), b = Mathf.Abs(v.y), c = Mathf.Abs(v.z);
            return Mathf.Max(Mathf.Min(a, b), Mathf.Min(Mathf.Max(a, b), c));
        }

        /// <summary>Premier obstacle touché (les obstacles marqués dans <paramref name="skip"/> sont ignorés).</summary>
        static int FirstOverlap(Bounds b, List<Bounds> list, List<bool> skip)
        {
            for (int i = 0; i < list.Count; i++)
                if ((skip == null || !skip[i]) && list[i].Intersects(b)) return i;
            return -1;
        }

        static bool IsWallTrim(string name) =>
            name.StartsWith("Soubassement", System.StringComparison.Ordinal) || name.StartsWith("Faience", System.StringComparison.Ordinal)
            || name.StartsWith("Plinthe", System.StringComparison.Ordinal) || name.StartsWith("Chanfrein", System.StringComparison.Ordinal);

        static bool Overlaps(Bounds b, List<Bounds> list)
        {
            for (int i = 0; i < list.Count; i++)
                if (list[i].Intersects(b)) return true;
            return false;
        }

        static void Shuffle<T>(List<T> list, System.Random random)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }

        static Bounds PropBounds(DetailProp prop, Vector3 origin, Quaternion rotation)
        {
            bool first = true;
            var bounds = new Bounds(origin, Vector3.zero);
            foreach (DetailPart part in prop.Parts)
            {
                Quaternion partRotation = rotation * Quaternion.Euler(part.Euler);
                Vector3 center = origin + rotation * part.Position;
                // Cylindre Unity : hauteur 2 × échelle Y.
                Vector3 half = part.Type == PrimitiveType.Cylinder ? new Vector3(part.Scale.x, part.Scale.y * 2f, part.Scale.z) * 0.5f : part.Scale * 0.5f;
                for (int i = 0; i < 8; i++)
                {
                    var corner = new Vector3((i & 1) == 0 ? -half.x : half.x, (i & 2) == 0 ? -half.y : half.y, (i & 4) == 0 ? -half.z : half.z);
                    Vector3 p = center + partRotation * corner;
                    if (first) { bounds = new Bounds(p, Vector3.zero); first = false; }
                    else bounds.Encapsulate(p);
                }
            }
            return bounds;
        }

        static void BuildProp(DetailProp prop, Transform parent, Vector3 origin, Quaternion rotation)
        {
            foreach (DetailPart part in prop.Parts)
            {
                if (part.Material == null) continue;
                // Budget : une sphère Unity fait 768 triangles. Les dômes (bouteilles, extincteur) deviennent un disque épais
                // (80 triangles), on ne voit pas la différence à 1 m sur un objet mural.
                bool dome = part.Type == PrimitiveType.Sphere;
                PrimitiveType type = dome ? PrimitiveType.Cylinder : part.Type;
                Vector3 scale = dome ? new Vector3(part.Scale.x * 0.82f, part.Scale.y * 0.32f, part.Scale.z * 0.82f) : part.Scale;
                GameObject go = Prim(type, prop.Name, parent, origin + rotation * part.Position, rotation * Quaternion.Euler(part.Euler), scale, part.Material, false);
                // Les arêtes arrondies (300 triangles par pièce) ne se voient que sur les volumes : plaques, lattes, aiguilles
                // et petites pièces gardent le cube simple (12 triangles).
                if (type == PrimitiveType.Cube)
                {
                    float smallest = Mathf.Min(scale.x, Mathf.Min(scale.y, scale.z));
                    float largest = Mathf.Max(scale.x, Mathf.Max(scale.y, scale.z));
                    if (smallest < 0.04f || largest < 0.15f) go.GetComponent<MeshFilter>().sharedMesh = PlainCube;
                }
                Static(go);
            }
            if (prop.SignFr == null) return;
            // Texte de la plaque : un TextMeshPro se lit vers son -Z, il regarde donc la pièce depuis le mur.
            TextMeshPro text = Text(parent, "Signaletique", origin + rotation * prop.SignPosition, Quaternion.LookRotation(-(rotation * Vector3.forward), Vector3.up),
                prop.SignBox, prop.SignSize, prop.SignColor, false);
            text.text = prop.SignFr;
            text.fontStyle = FontStyles.Bold;
            text.enableAutoSizing = true;
            text.fontSizeMin = 0.1f;
            text.fontSizeMax = prop.SignSize;
            SetFields(text.gameObject.AddComponent<LocalizedText>(), ("french", prop.SignFr), ("english", prop.SignEn));
        }

        /// <summary>Fusionne les pièces par matériau (maillages enregistrés dans Art/Meshes, UV de lightmap générées). Les textes restent.</summary>
        static void CombineDetails(Transform module, int floorIndex)
        {
            var groups = new Dictionary<Material, List<CombineInstance>>();
            var sources = new List<GameObject>();
            Matrix4x4 toModule = module.worldToLocalMatrix;
            foreach (MeshFilter filter in module.GetComponentsInChildren<MeshFilter>(true))
            {
                var renderer = filter.GetComponent<MeshRenderer>();
                if (renderer == null || filter.sharedMesh == null || renderer.sharedMaterial == null || filter.GetComponent<TMP_Text>() != null) continue;
                if (!groups.TryGetValue(renderer.sharedMaterial, out List<CombineInstance> list)) groups[renderer.sharedMaterial] = list = new List<CombineInstance>();
                list.Add(new CombineInstance { mesh = filter.sharedMesh, transform = toModule * filter.transform.localToWorldMatrix });
                sources.Add(filter.gameObject);
            }
            foreach (GameObject source in sources) Object.DestroyImmediate(source);
            foreach (KeyValuePair<Material, List<CombineInstance>> entry in groups)
            {
                string name = $"Details_E{floorIndex + 1}_{entry.Key.name}";
                var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
                mesh.CombineMeshes(entry.Value.ToArray(), true, true);
                mesh.RecalculateBounds();
                Unwrapping.GenerateSecondaryUVSet(mesh);
                var go = new GameObject(name);
                go.transform.SetParent(module, false);
                go.AddComponent<MeshFilter>().sharedMesh = SurfaceMesh(name, mesh);
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = entry.Key;
                renderer.shadowCastingMode = ShadowCastingMode.On;
                renderer.receiveShadows = false;
                Static(go);
            }
        }
    }
}
