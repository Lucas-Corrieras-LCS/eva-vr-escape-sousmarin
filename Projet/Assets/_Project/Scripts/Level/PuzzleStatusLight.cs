using UnityEngine;

namespace Abysses.Level
{
    /// <summary>
    /// Bandeau d'état commun à toutes les énigmes, posé en haut de leur encadrement :
    /// rouge qui pulse tant que l'énigme reste à faire, vert fixe une fois résolue.
    /// À la résolution, l'encadrement quitte sa couleur de famille pour un métal neutre : d'un coup d'œil sur un module,
    /// on voit ce qui reste à faire. Échange de matériaux partagés seulement (pas de propriétés par objet : le
    /// regroupement des appels de rendu est conservé) ; le clignotement ne change de matériau que deux fois par période.
    /// </summary>
    public class PuzzleStatusLight : MonoBehaviour
    {
        [SerializeField] PuzzleObjective objective;
        [SerializeField] Renderer lamp;
        [SerializeField] Material todoOn;
        [SerializeField] Material todoOff;
        [SerializeField] Material solved;
        [Tooltip("Encadrement de l'appareil : passe au matériau neutre une fois l'énigme résolue.")]
        [SerializeField] Renderer frame;
        [SerializeField] Material frameSolved;
        [Tooltip("Durée d'un cycle allumé + éteint (secondes).")]
        [SerializeField] float period = 1.6f;

        Material frameDefault;
        bool isSolved;
        bool lit = true;
        float offset;

        void Awake()
        {
            if (frame != null) frameDefault = frame.sharedMaterial;
            // L'énigme est souvent posée sur un parent après la construction de l'appareil : on la retrouve ici.
            if (objective == null) objective = GetComponentInParent<PuzzleObjective>();
            // Appareil sans énigme à résoudre : pas de bandeau.
            if (objective == null && lamp != null) lamp.enabled = false;
            // Décalage propre à chaque appareil : les bandeaux d'un module ne clignotent pas à l'unisson.
            offset = Mathf.Abs(transform.position.x * 0.37f + transform.position.z * 0.61f) % period;
        }

        void OnEnable()
        {
            if (objective == null) return;
            objective.StateChanged += Apply;
            Apply(objective.IsSpawned && objective.Solved.Value);
        }

        void OnDisable()
        {
            if (objective != null) objective.StateChanged -= Apply;
        }

        void Apply(bool solvedNow)
        {
            isSolved = solvedNow;
            if (lamp != null) lamp.sharedMaterial = solvedNow ? solved : todoOn;
            lit = true;
            if (frame != null && frameSolved != null) frame.sharedMaterial = solvedNow ? frameSolved : frameDefault;
        }

        void Update()
        {
            if (isSolved || lamp == null) return;
            bool on = Mathf.Repeat(Time.time + offset, period) < period * 0.6f;
            if (on == lit) return;
            lit = on;
            lamp.sharedMaterial = on ? todoOn : todoOff;
        }
    }
}
