using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Abysses.EditorTools
{
    /// <summary>
    /// Empreinte de version réseau : un hachage du code du jeu et de la liste des prefabs réseau, écrit dans
    /// <c>Resources/AbyssesNetworkVersion.txt</c> à chaque recompilation et avant chaque build.
    /// Deux casques dont l'APK diffère (un casque oublié lors d'une mise à jour) ne peuvent pas jouer ensemble : Netcode les
    /// déconnecte sans explication. Avec l'empreinte, le menu dit clairement « version différente » avant même de se connecter.
    /// Le fichier n'est pas versionné (il se régénère tout seul à l'ouverture du projet).
    /// </summary>
    [InitializeOnLoad]
    public class AbyssesNetworkVersion : IPreprocessBuildWithReport
    {
        const string OutputPath = "Assets/_Project/Resources/AbyssesNetworkVersion.txt";

        public int callbackOrder => -100;

        static AbyssesNetworkVersion() => EditorApplication.delayCall += () => Write(false);

        public void OnPreprocessBuild(BuildReport report) => Write(true);

        /// <summary>Recalcule l'empreinte et réécrit le fichier s'il a changé.</summary>
        public static string Write(bool force)
        {
            string hash = Compute();
            string current = File.Exists(OutputPath) ? File.ReadAllText(OutputPath).Trim() : string.Empty;
            if (force || current != hash)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(OutputPath));
                File.WriteAllText(OutputPath, hash);
                AssetDatabase.ImportAsset(OutputPath, ImportAssetOptions.ForceSynchronousImport);
            }
            return hash;
        }

        static string Compute()
        {
            // Code de jeu (tout ce qui est compilé dans le casque) + prefabs réseau : ce qui doit être identique entre machines.
            var files = Directory.GetFiles("Assets/_Project/Scripts", "*.cs", SearchOption.AllDirectories)
                .Select(p => p.Replace('\\', '/'))
                .OrderBy(p => p, StringComparer.Ordinal)
                .ToList();
            if (File.Exists("Assets/DefaultNetworkPrefabs.asset")) files.Add("Assets/DefaultNetworkPrefabs.asset");
            using var sha = SHA1.Create();
            var all = new StringBuilder();
            foreach (string file in files)
            {
                // Fins de ligne normalisées : un clone Windows et un clone Mac donnent la même empreinte.
                all.Append(file).Append('\n').Append(File.ReadAllText(file).Replace("\r\n", "\n")).Append('\n');
            }
            // Objets réseau posés dans les scènes : leurs identifiants changent à chaque reconstruction. Deux APK du même code mais de
            // scènes régénérées chacun de son côté se connecteraient puis se bloqueraient à l'arrivée sur un étage.
            foreach (string scene in Directory.GetFiles("Assets/_Project/Scenes", "*.unity").Select(p => p.Replace('\\', '/')).OrderBy(p => p, StringComparer.Ordinal))
            foreach (string line in File.ReadLines(scene))
                if (line.Contains("GlobalObjectIdHash:")) all.Append(line.Trim()).Append('\n');
            byte[] digest = sha.ComputeHash(Encoding.UTF8.GetBytes(all.ToString()));
            return BitConverter.ToString(digest, 0, 4).Replace("-", string.Empty);
        }
    }
}
