using System;
using System.Collections.Generic;
using UnityEngine;
using Unity.Netcode.Components;
using Abysses.Core;

namespace Abysses.Level
{
    /// <summary>
    /// Tri par module : n'envoie au GPU que ce que le joueur peut voir depuis son module.
    /// Un étage compte environ 2 000 objets répartis dans 4 modules fermés ; sans ce tri, le casque dessinait les 4 modules
    /// à travers les murs. L'occlusion culling d'Unity ne convient pas : les 4 étages (scènes additives) occupent le même espace.
    ///
    /// Un objet d'un autre module n'est rendu que s'il est dans la pyramide qui part de la tête et passe par une ouverture
    /// (hublot, sas) du mur commun, puis par l'ouverture d'en face. Les parois qui bordent les allées se voient dès la première
    /// ouverture, même celles du module en diagonale. L'océan passe par les hublots du mur extérieur.
    /// Partout, les pièces trop petites à l'écran (boulons lointains) sont écartées.
    ///
    /// Ne touche qu'à <see cref="Renderer.forceRenderingOff"/> : aucun conflit avec les scripts qui pilotent `enabled`.
    /// Les plongeurs et les objets qui changent de module (fusibles, lests, lampe) ne sont jamais cachés.
    /// </summary>
    [DefaultExecutionOrder(500)]
    public class ModuleVisibility : MonoBehaviour
    {
        /// <summary>Ouverture d'un mur du module <see cref="Quadrant"/>, vers un autre module ou vers l'océan (Target = -1).</summary>
        [Serializable]
        public struct Portal
        {
            public int Quadrant;
            public int Target;
            /// <summary>Coins bas gauche et haut droit (le mur est parallèle à X ou à Z).</summary>
            public Vector3 Min, Max;
        }

        [SerializeField] Portal[] portals = Array.Empty<Portal>();
        [Tooltip("Salle commune vitrée : aucun mur ne cache rien, seule la taille à l'écran compte.")]
        [SerializeField] bool openHall;
        [SerializeField] float roomHeight = 3.2f;
        [Tooltip("Taille à l'écran (rayon / distance) sous laquelle un objet n'est plus dessiné, dans son module puis dans les autres.")]
        [SerializeField] float minSize = 0.0035f;
        [SerializeField] float minSizeOther = 0.007f;

        /// <summary>L'évaluation complète est étalée sur ce nombre d'images.</summary>
        const int Slices = 4;
        /// <summary>Marge autour des ouvertures : écart entre les yeux + déplacement de la tête pendant une évaluation.</summary>
        const float PortalMargin = 0.2f;
        const float BoundsMargin = 0.12f;
        /// <summary>Épaisseur (murs, sas) le long d'une allée, où l'ouverture d'en face ne restreint pas la vue.</summary>
        const float WallZone = 0.6f;

        const int Anywhere = 4, OceanSouth = 5, OceanNorth = 6;

        struct Item
        {
            public Renderer Renderer;
            public Vector3 Center, Extents;
            public float Radius;
            public int Room;
            /// <summary>Borde une allée entre deux modules.</summary>
            public bool Aisle;
            /// <summary>Se déplace dans l'océan : sa position de départ ne dit rien, on ne teste que le côté.</summary>
            public bool Drifting;
            public bool Hidden;
        }

        /// <summary>Pyramide issue de la tête : 4 plans passant par la tête et les bords de l'ouverture.</summary>
        struct Pyramid
        {
            public Vector3 A, B, C, D;
            /// <summary>Tête dans l'épaisseur du mur ou collée à la vitre : tout est visible.</summary>
            public bool All;
        }

        struct Passage
        {
            public int Target;
            public Pyramid Near, Far;
        }

        Item[] items = Array.Empty<Item>();
        readonly List<Passage> passages = new List<Passage>();
        readonly List<Pyramid> shared = new List<Pyramid>();
        readonly List<Pyramid> ocean = new List<Pyramid>();
        bool seesSouth, seesNorth;
        Vector3 eye;
        int room = -1;
        int cursor;
        Camera view;

        public int Count => items.Length;
        public int HiddenCount
        {
            get
            {
                int n = 0;
                foreach (Item item in items) if (item.Hidden) n++;
                return n;
            }
        }

        void Start() => Collect();

        void OnDisable()
        {
            for (int i = 0; i < items.Length; i++) Show(ref items[i], true);
        }

        void LateUpdate()
        {
            if (view == null || !view.isActiveAndEnabled) view = Camera.main;
            if (items.Length == 0) return;
            // Pas de caméra de joueur : le pupitre a pris la main, ses caméras regardent partout. Hors module : tout est rendu.
            Locate(view != null ? view.transform.position : Vector3.down);
            int count = (items.Length + Slices - 1) / Slices;
            for (int k = 0; k < count; k++)
            {
                if (++cursor >= items.Length) cursor = 0;
                Show(ref items[cursor], Visible(items[cursor]));
            }
        }

        /// <summary>Évaluation complète et immédiate depuis un point de vue (contrôle dans l'éditeur).</summary>
        public void EvaluateNow(Vector3 head)
        {
            Locate(head);
            for (int i = 0; i < items.Length; i++) Show(ref items[i], Visible(items[i]));
        }

        // ------------------------------------------------------------------ Recensement

        public void Collect()
        {
            var renderers = new List<Renderer>();
            foreach (GameObject root in gameObject.scene.GetRootGameObjects()) renderers.AddRange(root.GetComponentsInChildren<Renderer>(true));
            // Les cabines vivent dans la scène Station mais restent au centre de chaque module.
            foreach (ElevatorCabin cabin in FindObjectsByType<ElevatorCabin>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                renderers.AddRange(cabin.GetComponentsInChildren<Renderer>(true));

            var list = new List<Item>(renderers.Count);
            foreach (Renderer r in renderers)
            {
                if (r is ParticleSystemRenderer || r.GetComponentInParent<Rigidbody>(true) != null || r.GetComponentInParent<NetworkTransform>(true) != null) continue;
                Bounds bounds = WorldBounds(r);
                var item = new Item { Renderer = r, Center = bounds.center, Extents = bounds.extents + Vector3.one * BoundsMargin, Radius = bounds.extents.magnitude };
                item.Room = RoomOf(bounds);
                item.Aisle = item.Room < Anywhere && AlongAisle(bounds, item.Room);
                if (item.Room >= OceanSouth) item.Drifting = r.GetComponentInParent<OceanDrifter>(true) != null || r.GetComponentInParent<FishSchool>(true) != null;
                list.Add(item);
            }
            items = list.ToArray();
            cursor = 0;
        }

        static Bounds WorldBounds(Renderer r)
        {
            Bounds bounds = r.bounds;
            // Objet inactif au chargement : Unity n'a pas encore calculé son volume. (Lot statique : le maillage est celui du lot.)
            if (!r.isPartOfStaticBatch && r.TryGetComponent(out MeshFilter filter) && filter.sharedMesh != null && filter.sharedMesh.vertexCount > 0)
                bounds = Transformed(filter.sharedMesh.bounds, r.transform.localToWorldMatrix);
            // Texte : le contenu change en jeu, on prend le cadre entier.
            if (r.transform is RectTransform rect)
            {
                var frame = new Bounds(rect.rect.center, new Vector3(rect.rect.width, rect.rect.height, 0.01f));
                Bounds world = Transformed(frame, rect.localToWorldMatrix);
                if (bounds.size == Vector3.zero) bounds = world;
                else bounds.Encapsulate(world);
            }
            // Pièce qui tourne : volume balayé autour de son pivot.
            Spin spin = r.GetComponentInParent<Spin>(true);
            if (spin != null)
            {
                Vector3 pivot = spin.transform.position;
                float reach = (bounds.center - pivot).magnitude + bounds.extents.magnitude;
                bounds = new Bounds(pivot, Vector3.one * reach * 2f);
            }
            return bounds;
        }

        static Bounds Transformed(Bounds local, Matrix4x4 m)
        {
            Vector3 e = local.extents;
            var extents = new Vector3(
                Mathf.Abs(m.m00) * e.x + Mathf.Abs(m.m01) * e.y + Mathf.Abs(m.m02) * e.z,
                Mathf.Abs(m.m10) * e.x + Mathf.Abs(m.m11) * e.y + Mathf.Abs(m.m12) * e.z,
                Mathf.Abs(m.m20) * e.x + Mathf.Abs(m.m21) * e.y + Mathf.Abs(m.m22) * e.z);
            return new Bounds(m.MultiplyPoint3x4(local.center), extents * 2f);
        }

        static int RoomOf(Bounds bounds)
        {
            if (bounds.max.z < 0.1f) return OceanSouth;
            if (bounds.min.z > PlayArea.ArenaDepth - 0.1f) return OceanNorth;
            for (int q = 0; q < PlayArea.QuadrantCount; q++)
            {
                Rect rect = PlayArea.GetRect(q, -0.06f);
                if (bounds.center.x < rect.xMin || bounds.center.x > rect.xMax || bounds.center.z < rect.yMin || bounds.center.z > rect.yMax) continue;
                // À cheval sur l'allée ou sur un autre module (sas, code frappé, conduites, réacteur) : toujours rendu.
                // Vers l'extérieur, un débord est sans conséquence.
                bool alongX = q % 2 == 0 ? bounds.max.x <= rect.xMax : bounds.min.x >= rect.xMin;
                bool alongZ = q < 2 ? bounds.max.z <= rect.yMax : bounds.min.z >= rect.yMin;
                return alongX && alongZ ? q : Anywhere;
            }
            return Anywhere;
        }

        // ------------------------------------------------------------------ Point de vue

        void Locate(Vector3 head)
        {
            eye = head;
            room = -1;
            // Hors d'un module (allée, vue du maître du jeu, surface) : tout est rendu.
            if (head.y > 0f && head.y < roomHeight)
                for (int q = 0; q < PlayArea.QuadrantCount; q++)
                    if (PlayArea.IsInside(q, head, 0.1f)) room = q;
            passages.Clear();
            shared.Clear();
            ocean.Clear();
            seesSouth = seesNorth = false;
            if (room < 0 || openHall) return;

            foreach (Portal near in portals)
            {
                if (near.Quadrant != room) continue;
                Pyramid first = Through(near);
                if (near.Target < 0)
                {
                    ocean.Add(first);
                    continue;
                }
                shared.Add(first);
                foreach (Portal far in portals)
                {
                    if (far.Quadrant != near.Target || far.Target != room) continue;
                    Vector3 center = (far.Min + far.Max) * 0.5f, extents = (far.Max - far.Min) * 0.5f;
                    if (Inside(first, center, extents)) passages.Add(new Passage { Target = near.Target, Near = first, Far = Through(far) });
                }
            }
            // L'océan vu au travers du module voisin : tout le côté dès qu'un de ses hublots est en vue.
            foreach (Portal outer in portals)
            {
                if (outer.Target >= 0 || outer.Quadrant == room) continue;
                Vector3 center = (outer.Min + outer.Max) * 0.5f, extents = (outer.Max - outer.Min) * 0.5f;
                foreach (Passage p in passages)
                {
                    if (p.Target != outer.Quadrant || !Inside(p.Near, center, extents) || !Inside(p.Far, center, extents)) continue;
                    if (outer.Quadrant < 2) seesSouth = true;
                    else seesNorth = true;
                }
            }
        }

        Pyramid Through(Portal portal)
        {
            Vector3 min = portal.Min, max = portal.Max;
            bool alongX = max.x - min.x > max.z - min.z;
            float distance = alongX ? Mathf.Abs(eye.z - min.z) : Mathf.Abs(eye.x - min.x);
            if (distance < 0.25f) return new Pyramid { All = true };
            Vector3 side = alongX ? Vector3.right : Vector3.forward;
            Vector3 bottomLeft = min - side * PortalMargin - Vector3.up * PortalMargin;
            Vector3 topRight = max + side * PortalMargin + Vector3.up * PortalMargin;
            Vector3 bottomRight = new Vector3(topRight.x, bottomLeft.y, topRight.z), topLeft = new Vector3(bottomLeft.x, topRight.y, bottomLeft.z);
            Vector3 center = (bottomLeft + topRight) * 0.5f - eye;
            return new Pyramid
            {
                A = Side(bottomLeft, bottomRight, center), B = Side(bottomRight, topRight, center),
                C = Side(topRight, topLeft, center), D = Side(topLeft, bottomLeft, center),
            };
        }

        /// <summary>Normale (vers l'intérieur) du plan passant par la tête et deux coins.</summary>
        Vector3 Side(Vector3 a, Vector3 b, Vector3 toCenter)
        {
            Vector3 normal = Vector3.Cross(a - eye, b - eye);
            return Vector3.Dot(normal, toCenter) < 0f ? -normal : normal;
        }

        bool Inside(in Pyramid p, Vector3 center, Vector3 extents)
        {
            if (p.All) return true;
            Vector3 d = center - eye;
            return Front(p.A, d, extents) && Front(p.B, d, extents) && Front(p.C, d, extents) && Front(p.D, d, extents);
        }

        static bool Front(Vector3 n, Vector3 d, Vector3 e) =>
            n.x * d.x + n.y * d.y + n.z * d.z + Mathf.Abs(n.x) * e.x + Mathf.Abs(n.y) * e.y + Mathf.Abs(n.z) * e.z >= 0f;

        // ------------------------------------------------------------------ Tri

        bool Visible(in Item item)
        {
            if (room < 0) return true;
            // Distance au plus proche point du volume : un mur de 14 m dont le centre est loin reste « grand ».
            float dx = Mathf.Max(0f, Mathf.Abs(item.Center.x - eye.x) - item.Extents.x);
            float dy = Mathf.Max(0f, Mathf.Abs(item.Center.y - eye.y) - item.Extents.y);
            float dz = Mathf.Max(0f, Mathf.Abs(item.Center.z - eye.z) - item.Extents.z);
            float limit = item.Room == room || item.Drifting ? minSize : minSizeOther;
            if (item.Radius * item.Radius < limit * limit * (dx * dx + dy * dy + dz * dz)) return false;
            if (openHall || item.Room == room || item.Room == Anywhere) return true;

            if (item.Room >= OceanSouth)
            {
                bool south = item.Room == OceanSouth;
                if (south ? seesSouth : seesNorth) return true;
                if (south != room < 2) return false;
                if (item.Drifting) return true;
                foreach (Pyramid p in ocean) if (Inside(p, item.Center, item.Extents)) return true;
                return false;
            }

            if (item.Aisle)
                foreach (Pyramid p in shared)
                    if (Inside(p, item.Center, item.Extents)) return true;
            foreach (Passage p in passages)
                if (p.Target == item.Room && Inside(p.Near, item.Center, item.Extents) && Inside(p.Far, item.Center, item.Extents)) return true;
            return false;
        }

        static bool AlongAisle(Bounds bounds, int q)
        {
            Rect rect = PlayArea.GetRect(q);
            bool x = q % 2 == 0 ? bounds.max.x > rect.xMax - WallZone : bounds.min.x < rect.xMin + WallZone;
            bool z = q < 2 ? bounds.max.z > rect.yMax - WallZone : bounds.min.z < rect.yMin + WallZone;
            return x || z;
        }

        static void Show(ref Item item, bool visible)
        {
            if (item.Hidden == !visible) return;
            item.Hidden = !visible;
            if (item.Renderer != null) item.Renderer.forceRenderingOff = !visible;
        }
    }
}
