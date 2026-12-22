using System.Collections;
using UnityEngine;
using Abysses.Player;

namespace Abysses.Level
{
    /// <summary>
    /// Fin de partie (étage 3) : la station remonte, la lumière de la surface revient.
    /// La lumière revient en trois paliers calés sur les chocs du son final (la station se libère par à-coups) :
    /// à chaque palier, éclair bref, vibration des manettes, puis brouillard, ambiance et faisceau montent d'un cran.
    /// </summary>
    public class FloorFinale : MonoBehaviour
    {
        [SerializeField] Light sunbeam;
        [SerializeField, Min(0f)] float sunbeamIntensity = 4f;
        [SerializeField] Color surfaceFog = new Color(0.35f, 0.62f, 0.72f);
        [SerializeField, Range(0f, 0.2f)] float surfaceFogDensity = 0.015f;
        [SerializeField] Color surfaceAmbient = new Color(0.35f, 0.5f, 0.55f);
        [SerializeField, Min(0.5f)] float duration = 6f;
        [SerializeField] ParticleSystem[] bubbles;
        [SerializeField] AudioSource finaleSound;
        [Tooltip("Rayon de lumière visible (cône additif), révélé en fondu avec le faisceau.")]
        [SerializeField] Renderer sunShaft;
        [SerializeField] Color sunShaftColor = new Color(0.75f, 0.92f, 1f, 0.35f);
        [Tooltip("Instants des paliers (s), les mêmes que les chocs du son final.")]
        [SerializeField] float[] steps = { 0.8f, 2.3f, 3.8f };
        [Tooltip("Surcroît de lumière à l'instant d'un palier, qui retombe en une demi-seconde.")]
        [SerializeField, Range(0f, 1f)] float flash = 0.35f;

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        bool played;
        MaterialPropertyBlock shaftBlock;

        void OnEnable() => GameStateManager.PhaseChanged += OnPhaseChanged;
        void OnDisable() => GameStateManager.PhaseChanged -= OnPhaseChanged;

        void Start()
        {
            if (sunbeam != null) sunbeam.intensity = 0f;
            if (sunShaft != null) sunShaft.enabled = false;
        }

        void OnPhaseChanged(GamePhase phase)
        {
            if (phase != GamePhase.Finished || played) return;
            played = true;
            StartCoroutine(Ascend());
        }

        IEnumerator Ascend()
        {
            for (int i = 0; i < bubbles.Length; i++)
                if (bubbles[i] != null) bubbles[i].Play();
            if (finaleSound != null) finaleSound.Play();

            Color fogFrom = RenderSettings.fogColor;
            float densityFrom = RenderSettings.fogDensity;
            Color ambientFrom = RenderSettings.ambientLight;
            Camera main = Camera.main;
            if (sunShaft != null)
            {
                shaftBlock = new MaterialPropertyBlock();
                sunShaft.enabled = true;
            }

            int reached = 0;
            for (float time = 0f; time < duration; time += Time.deltaTime)
            {
                // Niveau visé : un tiers de plus à chaque palier atteint, approché en douceur ; éclair à l'instant du palier.
                while (reached < steps.Length && time >= steps[reached])
                {
                    reached++;
                    LocalRig.Pulse(0.35f + 0.2f * reached, 0.18f);
                }
                float target = steps.Length > 0 ? reached / (float)steps.Length : Mathf.Clamp01(time / duration);
                float since = reached > 0 ? time - steps[reached - 1] : 99f;
                float k = Mathf.Lerp(target - 1f / Mathf.Max(1, steps.Length), target, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(since / 0.6f)));
                k = Mathf.Max(0f, k);
                float burst = k + flash * Mathf.Exp(-since * 6f) * (reached > 0 ? 1f : 0f);
                RenderSettings.fogColor = Color.Lerp(fogFrom, surfaceFog, k);
                RenderSettings.fogDensity = Mathf.Lerp(densityFrom, surfaceFogDensity, k);
                RenderSettings.ambientLight = Color.Lerp(ambientFrom, surfaceAmbient, burst);
                if (main != null) main.backgroundColor = RenderSettings.fogColor;
                if (sunbeam != null) sunbeam.intensity = burst * sunbeamIntensity;
                if (sunShaft != null)
                {
                    shaftBlock.SetColor(BaseColorId, sunShaftColor * burst);
                    sunShaft.SetPropertyBlock(shaftBlock);
                }
                yield return null;
            }
        }
    }
}
