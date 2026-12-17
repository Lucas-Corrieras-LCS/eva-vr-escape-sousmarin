using System;
using System.Collections;
using Unity.Netcode;
using UnityEngine;
using Abysses.Level;
using Abysses.Player;

namespace Abysses.Interaction
{
    /// <summary>
    /// Digicode à symboles. Le code est tiré au hasard par le serveur à chaque partie
    /// et affiché ailleurs (<see cref="CodeDisplay"/>, en général sur le mur du module voisin).
    /// Règle à interpréter (l'indice ne se recopie pas tel quel) : chaque symbole affiché porte une marque A ou B, et la
    /// plaque du digicode dit de taper d'abord les symboles B, puis les A, chaque groupe de gauche à droite. Celui qui voit
    /// le code ne connaît pas la règle et inversement : il faut combiner les deux sources de vive voix.
    /// La saisie est locale ; seule la proposition complète part au serveur.
    /// </summary>
    public class CodeKeypad : NetworkBehaviour
    {
        public const int CodeLength = 4;
        public const int SymbolCount = 6;
        const int BitsPerSymbol = 3;
        /// <summary>Les marques A/B sont rangées après les symboles, un bit par position (1 = B).</summary>
        const int MarkShift = CodeLength * BitsPerSymbol;
        /// <summary>Exactement deux B, jamais les deux premiers : l'ordre de saisie diffère toujours de l'ordre affiché.</summary>
        static readonly int[] MarkMasks = { 0b0101, 0b1001, 0b0110, 0b1010, 0b1100 };

        [SerializeField] PuzzleObjective objective;
        [Tooltip("Cases d'affichage de la saisie (4).")]
        [SerializeField] Renderer[] entrySlots;
        [Tooltip("Un matériau par symbole (6).")]
        [SerializeField] Material[] symbolMaterials;
        [SerializeField] Material emptySlotMaterial;
        [SerializeField] Renderer statusLight;
        [SerializeField] Material idleMaterial;
        [SerializeField] Material successMaterial;
        [SerializeField] Material errorMaterial;
        [SerializeField] AudioSource keySound;
        [SerializeField] AudioSource errorSound;
        [SerializeField] AudioSource successSound;

        public readonly NetworkVariable<int> Code = new NetworkVariable<int>(-1);

        /// <summary>Le code vient d'être connu (pour les afficheurs).</summary>
        public event Action<int> CodeChanged;

        public Material[] SymbolMaterials => symbolMaterials;

        readonly int[] entry = new int[CodeLength];
        int entryCount;
        WaitForSeconds errorDelay;

        public static int SymbolAt(int code, int index) => (code >> (index * BitsPerSymbol)) & ((1 << BitsPerSymbol) - 1);

        /// <summary>Vrai si le symbole affiché en position <paramref name="index"/> porte la marque B.</summary>
        public static bool IsMarkedB(int code, int index) => ((code >> (MarkShift + index)) & 1) != 0;

        /// <summary>Saisie attendue : les symboles B de gauche à droite, puis les A de gauche à droite.</summary>
        public static int ExpectedEntry(int code)
        {
            int entry = 0, typed = 0;
            for (int pass = 0; pass < 2; pass++)
                for (int i = 0; i < CodeLength; i++)
                    if (IsMarkedB(code, i) == (pass == 0)) entry |= SymbolAt(code, i) << (typed++ * BitsPerSymbol);
            return entry;
        }

        void Awake() => errorDelay = new WaitForSeconds(1f);

        public override void OnNetworkSpawn()
        {
            if (IsServer) Code.Value = GenerateCode();
            Code.OnValueChanged += OnCodeChanged;
            objective.StateChanged += OnObjectiveChanged;
            ClearEntry();
            SetStatus(objective.Solved.Value ? successMaterial : idleMaterial);
            CodeChanged?.Invoke(Code.Value);
        }

        public override void OnNetworkDespawn()
        {
            Code.OnValueChanged -= OnCodeChanged;
            objective.StateChanged -= OnObjectiveChanged;
        }

        static int GenerateCode()
        {
            // Avec des symboles répétés, la règle peut redonner l'ordre affiché : on retire, la recopie naïve doit échouer.
            while (true)
            {
                int code = 0;
                for (int i = 0; i < CodeLength; i++)
                    code |= UnityEngine.Random.Range(0, SymbolCount) << (i * BitsPerSymbol);
                code |= MarkMasks[UnityEngine.Random.Range(0, MarkMasks.Length)] << MarkShift;
                if (ExpectedEntry(code) != (code & ((1 << MarkShift) - 1))) return code;
            }
        }

        /// <summary>Appelé par un bouton du digicode (local).</summary>
        public void Press(int symbol)
        {
            if (!IsSpawned || objective.Solved.Value || entryCount >= CodeLength) return;
            if (keySound != null) keySound.Play();
            LocalRig.Pulse(0.25f, 0.03f);

            entry[entryCount] = symbol;
            if (entryCount < entrySlots.Length && entrySlots[entryCount] != null)
                entrySlots[entryCount].sharedMaterial = symbolMaterials[symbol];
            entryCount++;

            if (entryCount == CodeLength)
            {
                int attempt = 0;
                for (int i = 0; i < CodeLength; i++) attempt |= entry[i] << (i * BitsPerSymbol);
                SubmitRpc(attempt);
            }
        }

        [Rpc(SendTo.Server)]
        void SubmitRpc(int attempt)
        {
            if (objective.Solved.Value) return;
            if (Code.Value >= 0 && attempt == ExpectedEntry(Code.Value)) objective.ServerSolve();
            else RejectRpc();
        }

        [Rpc(SendTo.Everyone)]
        void RejectRpc()
        {
            if (errorSound != null) errorSound.Play();
            if (LocalRig.IsLocalOrShared(objective.Quadrant)) LocalRig.Pulse(0.6f, 0.25f);
            StopAllCoroutines();
            StartCoroutine(ShowError());
        }

        IEnumerator ShowError()
        {
            SetStatus(errorMaterial);
            yield return errorDelay;
            ClearEntry();
            if (!objective.Solved.Value) SetStatus(idleMaterial);
        }

        void OnCodeChanged(int previous, int current) => CodeChanged?.Invoke(current);

        void OnObjectiveChanged(bool solved)
        {
            if (!solved) return;
            StopAllCoroutines();
            SetStatus(successMaterial);
            if (successSound != null) successSound.Play();
        }

        void ClearEntry()
        {
            entryCount = 0;
            for (int i = 0; i < entrySlots.Length; i++)
                if (entrySlots[i] != null) entrySlots[i].sharedMaterial = emptySlotMaterial;
        }

        void SetStatus(Material material)
        {
            if (statusLight != null && material != null) statusLight.sharedMaterial = material;
        }
    }
}
