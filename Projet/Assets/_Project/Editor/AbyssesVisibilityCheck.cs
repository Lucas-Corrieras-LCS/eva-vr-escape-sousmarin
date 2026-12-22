using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Abysses.Core;
using Abysses.Level;

namespace Abysses.EditorTools
{
    /// <summary>
    /// Contrôle du tri par module (<see cref="ModuleVisibility"/>) : la même vue est rendue avec et sans tri depuis toute la
    /// surface d'un module, et les images sont comparées. Un objet caché à tort se voit donc ici, pas au casque.
    /// Mesure aussi le gain : nombre d'objets et de triangles dans le champ de vision, avant et après.
    /// </summary>
    public static class AbyssesVisibilityCheck
    {
        const int Size = 512;
        const int Tolerance = 14;
        static readonly string[] Floors = { "Etage1_Habitat", "Etage2_Labo", "Etage3_Ballasts", "Etage4_Coeur" };

        [MenuItem("Abysses/Vérifier le tri par module (image avec et sans)", priority = 23)]
        public static void Check()
        {
            int worstOverall = 0;
            var report = new System.Text.StringBuilder();
            var target = new RenderTexture(Size, Size, 24) { antiAliasing = 1, hideFlags = HideFlags.HideAndDontSave };
            var full = new Texture2D(Size, Size, TextureFormat.RGB24, false) { hideFlags = HideFlags.HideAndDontSave };
            var sorted = new Texture2D(Size, Size, TextureFormat.RGB24, false) { hideFlags = HideFlags.HideAndDontSave };
            foreach (string floor in Floors)
            {
                Scene station = EditorSceneManager.OpenScene("Assets/_Project/Scenes/Station.unity", OpenSceneMode.Single);
                foreach (GameObject root in station.GetRootGameObjects())
                    if (root.name != "Cabins") root.SetActive(false);
                Scene scene = EditorSceneManager.OpenScene("Assets/_Project/Scenes/" + floor + ".unity", OpenSceneMode.Additive);
                SceneManager.SetActiveScene(scene);
                LightProbes.Tetrahedralize();
                Color background = AbyssesCaptures.ApplyAmbience(scene);
                var visibility = Object.FindFirstObjectByType<ModuleVisibility>();
                visibility.Collect();
                var renderers = new List<Renderer>();
                foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                    if (r.enabled) renderers.Add(r);

                var go = new GameObject("CameraControle");
                var camera = go.AddComponent<Camera>();
                camera.enabled = false;
                camera.fieldOfView = 95f;
                camera.nearClipPlane = 0.05f;
                camera.farClipPlane = 60f;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = background;
                camera.targetTexture = target;

                long before = 0, after = 0;
                int maxBefore = 0, maxAfter = 0, views = 0, worst = 0, faulty = 0;
                string worstView = "";
                foreach (int q in new[] { 0, 3 })
                {
                    Rect rect = PlayArea.GetRect(q, 0.75f);
                    for (int ix = 0; ix <= 6; ix++)
                    for (int iz = 0; iz <= 3; iz++)
                    {
                        var eye = new Vector3(Mathf.Lerp(rect.xMin, rect.xMax, ix / 6f), 1.25f + 0.2f * ((ix + iz) % 3), Mathf.Lerp(rect.yMin, rect.yMax, iz / 3f));
                        for (int a = 0; a < 6; a++)
                        {
                            go.transform.SetPositionAndRotation(eye, Quaternion.Euler(3f, a * 60f + ix * 13f, 0f));
                            visibility.EvaluateNow(new Vector3(-50f, 1f, -50f));
                            int n0 = InView(camera, renderers);
                            Shoot(camera, target, full);
                            visibility.EvaluateNow(eye);
                            int n1 = InView(camera, renderers);
                            Shoot(camera, target, sorted);
                            before += n0; after += n1; views++;
                            maxBefore = Mathf.Max(maxBefore, n0); maxAfter = Mathf.Max(maxAfter, n1);
                            int different = Compare(full, sorted);
                            if (different > 60) faulty++;
                            if (different <= worst) continue;
                            worst = different;
                            worstView = $"Q{q} {eye.ToString("0.0")} cap {go.transform.eulerAngles.y:0}°";
                            File.WriteAllBytes(Path.Combine(Path.GetTempPath(), "abysses_tri_" + floor + "_sans.png"), full.EncodeToPNG());
                            File.WriteAllBytes(Path.Combine(Path.GetTempPath(), "abysses_tri_" + floor + "_avec.png"), sorted.EncodeToPNG());
                        }
                    }
                }
                visibility.EvaluateNow(new Vector3(-50f, 1f, -50f));
                Object.DestroyImmediate(go);
                worstOverall = Mathf.Max(worstOverall, worst);
                report.AppendLine($"[Abysses] Tri {floor} : objets dans le champ {before / views} → {after / views} en moyenne, {maxBefore} → {maxAfter} au pire ; " +
                    $"{faulty}/{views} vues différentes, pire écart {worst} px sur {Size * Size} ({worstView})");
            }
            RenderTexture.active = null;
            foreach (Object temporary in new Object[] { target, full, sorted }) Object.DestroyImmediate(temporary);
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/Station.unity", OpenSceneMode.Single);
            foreach (string line in report.ToString().Split('\n'))
                if (line.Length > 0) Debug.Log(line);
            Debug.Log($"[Abysses] Tri par module vérifié : pire écart {worstOverall} px");
        }

        static int InView(Camera camera, List<Renderer> renderers)
        {
            Plane[] planes = GeometryUtility.CalculateFrustumPlanes(camera);
            int n = 0;
            foreach (Renderer r in renderers)
                if (!r.forceRenderingOff && GeometryUtility.TestPlanesAABB(planes, r.bounds)) n++;
            return n;
        }

        static void Shoot(Camera camera, RenderTexture target, Texture2D into)
        {
            camera.Render();
            RenderTexture.active = target;
            into.ReadPixels(new Rect(0, 0, Size, Size), 0, 0, false);
        }

        static int Compare(Texture2D a, Texture2D b)
        {
            var x = a.GetRawTextureData<byte>();
            var y = b.GetRawTextureData<byte>();
            int different = 0;
            for (int i = 0; i + 2 < x.Length; i += 3)
                if (Mathf.Abs(x[i] - y[i]) > Tolerance || Mathf.Abs(x[i + 1] - y[i + 1]) > Tolerance || Mathf.Abs(x[i + 2] - y[i + 2]) > Tolerance) different++;
            return different;
        }
    }
}
