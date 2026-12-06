using TMPro;
using UnityEngine;
using VContainer;

namespace ProjectTimeline.Timeline
{
    /// <summary>
    /// Shows the boss's current phase (e.g. "Phase 2/3 · Enraged"). Hidden when the enemy has only one phase.
    /// Put on a TMP text in the enemy HUD; injected by GameLifetimeScope.
    /// </summary>
    [RequireComponent(typeof(TMP_Text))]
    public class BossPhaseLabel : MonoBehaviour
    {
        [Tooltip("{0} = phase number, {1} = total phases, {2} = phase name")]
        [SerializeField] private string format = "{2} ({0}/{1})";

        private TMP_Text label;
        private EnemyAIController enemyAI;

        [Inject]
        public void Construct(EnemyAIController enemyAI)
        {
            this.enemyAI = enemyAI;
        }

        private void Awake() => label = GetComponent<TMP_Text>();

        private void OnEnable()
        {
            if (enemyAI != null) enemyAI.PhaseChanged += Refresh;
            Refresh();
        }

        private void OnDisable()
        {
            if (enemyAI != null) enemyAI.PhaseChanged -= Refresh;
        }

        private void Refresh()
        {
            if (label == null) return;
            bool show = enemyAI != null && enemyAI.HasPhases;
            label.enabled = show;
            if (show) label.text = Format(format, enemyAI.CurrentPhaseNumber, enemyAI.PhaseCount, enemyAI.CurrentPhaseName);
        }

        public static string Format(string format, int number, int total, string name)
            => string.Format(string.IsNullOrEmpty(format) ? "{2}" : format, number, total, name);
    }
}
