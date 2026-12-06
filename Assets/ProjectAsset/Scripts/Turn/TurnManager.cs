using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using VContainer;

namespace ProjectTimeline.Timeline
{
    /// <summary>
    /// Runs the turn loop: Planning -> (Play) Executing slot-by-slot -> Victory / Defeat / next turn.
    /// Owns the planning-UI lock and the playhead animation. Turn bookkeeping lives in
    /// <see cref="TurnCommitService"/>, shared phase / turn number in <see cref="TurnState"/>.
    /// Dependencies are injected by <see cref="GameLifetimeScope"/>.
    /// </summary>
    public class TurnManager : MonoBehaviour
    {
        [Header("Execution Phase UI")]
        [SerializeField, Tooltip("'Play' button – locked during execution.")]
        private Button playButton;

        [SerializeField, Tooltip("Optional CanvasGroup wrapping the planning UI; disabled and dimmed during execution.")]
        private CanvasGroup planningUiGroup;

        [SerializeField, Tooltip("Optional panel shown when the enemy is defeated.")]
        private GameObject victoryPanel;

        [SerializeField, Tooltip("Optional panel shown when the player is defeated.")]
        private GameObject defeatPanel;

        [Header("Execution Timing")]
        [SerializeField, Range(0.1f, 3f), Tooltip("Seconds to pause on each slot before advancing the playhead.")]
        private float slotStepDuration = 0.8f;

        [SerializeField, Range(0f, 1.5f), Tooltip("Seconds to slide the playhead back to slot 0 after a turn. 0 = snap.")]
        private float playheadResetDuration = 0.4f;

        [Header("Events (optional)")]
        public UnityEvent OnVictory;
        public UnityEvent OnDefeat;
        [Tooltip("Raised after a turn is committed and control returns to the player.")]
        public UnityEvent OnTurnCommitted;

        private TimelineInspectorBridge bridge;
        private GameplayCardViewManager cards;
        private EnemyAIController enemyAI;
        private TurnCommitService commitService;
        private TurnState turnState;

        private Coroutine activeExecution;

        public TurnPhase CurrentPhase => turnState != null ? turnState.Phase : TurnPhase.Planning;
        public bool IsExecuting => CurrentPhase == TurnPhase.Executing;
        public int CurrentTurnNumber => turnState != null ? turnState.TurnNumber : 1;

        [Inject]
        public void Construct(TimelineInspectorBridge bridge, GameplayCardViewManager cards, EnemyAIController enemyAI,
                              TurnCommitService commitService, TurnState turnState)
        {
            this.bridge = bridge;
            this.cards = cards;
            this.enemyAI = enemyAI;
            this.commitService = commitService;
            this.turnState = turnState;
        }

        // ── Lifecycle ───────────────────────────────────────────────────

        private void Start()
        {
            if (turnState == null)
            {
                Debug.LogError("[TurnManager] Not injected. Add a GameLifetimeScope to the scene.", this);
                enabled = false;
                return;
            }

            if (playButton != null) playButton.onClick.AddListener(StartTimelinePlay);

            SetPhase(TurnPhase.Planning);
            enemyAI.CalculateNextTurnActions();

            if (cards.Presenter != null)
            {
                cards.Presenter.OnEnergyChanged += UpdatePlayButtonState;
                UpdatePlayButtonState(cards.Presenter.CurrentEnergy, cards.Presenter.MaxEnergy);
            }
        }

        private void OnDestroy()
        {
            if (playButton != null) playButton.onClick.RemoveListener(StartTimelinePlay);
            if (cards != null && cards.Presenter != null) cards.Presenter.OnEnergyChanged -= UpdatePlayButtonState;
        }

        /// <summary>Play is allowed only while planning and with non-negative energy.</summary>
        private void UpdatePlayButtonState(int currentEnergy, int maxEnergy)
        {
            if (CurrentPhase == TurnPhase.Planning && playButton != null)
                playButton.interactable = currentEnergy >= 0;
        }

        // ── Execution ───────────────────────────────────────────────────

        /// <summary>Entry point for the Play button.</summary>
        public void StartTimelinePlay()
        {
            if (CurrentPhase != TurnPhase.Planning)
            {
                Debug.LogWarning($"[TurnManager] StartTimelinePlay ignored – phase is {CurrentPhase}.");
                return;
            }
            if (bridge == null || bridge.Model == null)
            {
                Debug.LogWarning("[TurnManager] StartTimelinePlay aborted – timeline not ready.");
                return;
            }

            if (activeExecution != null) StopCoroutine(activeExecution);
            SetPhase(TurnPhase.Executing);
            activeExecution = StartCoroutine(ExecuteTimelineSlotsRoutine());
        }

        /// <summary>
        /// Steps the playhead through every slot with hit feedback, checking win/loss after each slot,
        /// then commits the turn and returns to planning.
        /// </summary>
        private IEnumerator ExecuteTimelineSlotsRoutine()
        {
            TimelineModel model = bridge.Model;

            for (int slot = 0; slot < TimelineModel.TIMELINE_SLOTS; slot++)
            {
                yield return new WaitForSeconds(slotStepDuration);

                bridge.targetScrubSlot = slot;
                bridge.playCombatFeedback = true;  // hit feedback only while the turn is playing
                bridge.SyncAndRunSimulation();
                bridge.playCombatFeedback = false;

                if (IsDefeated(model, CharacterID.Enemy))
                {
                    yield return EndBattleRoutine(TurnPhase.Victory, victoryPanel, OnVictory);
                    yield break;
                }
                if (IsDefeated(model, CharacterID.Player))
                {
                    yield return EndBattleRoutine(TurnPhase.Defeat, defeatPanel, OnDefeat);
                    yield break;
                }
            }

            // Snapshot results BEFORE the playhead reset re-simulates slot 0 and overwrites them
            var finalStates = new Dictionary<CharacterID, CharacterData>();
            foreach (var kvp in model.simulatedCharacters) finalStates[kvp.Key] = kvp.Value.Clone();
            int finalBonusDraw = model.bonusDrawNextTurn;
            int finalBonusEnergy = model.bonusEnergyNextTurn;

            yield return SmoothResetPlayheadRoutine();

            model.bonusDrawNextTurn = finalBonusDraw;
            model.bonusEnergyNextTurn = finalBonusEnergy;

            commitService.Commit(finalStates);
            SetPhase(TurnPhase.Planning);
            OnTurnCommitted?.Invoke();

            activeExecution = null;
        }

        private static bool IsDefeated(TimelineModel model, CharacterID id)
            => model.simulatedCharacters.TryGetValue(id, out var c) && c.currentHp <= 0;

        private IEnumerator EndBattleRoutine(TurnPhase phase, GameObject panel, UnityEvent evt)
        {
            Debug.Log($"[TurnManager] Battle ended: {phase}");
            SetPhase(phase);
            if (panel != null) panel.SetActive(true);
            evt?.Invoke();

            yield return new WaitForSeconds(0.5f);
            activeExecution = null;
        }

        /// <summary>Slides the playhead slider back to slot 0 (snaps when the duration is 0).</summary>
        private IEnumerator SmoothResetPlayheadRoutine()
        {
            Slider slider = bridge.PlayheadSlider;

            if (slider != null && playheadResetDuration > 0f)
            {
                float startValue = slider.value;
                float elapsed = 0f;
                while (elapsed < playheadResetDuration)
                {
                    elapsed += Time.deltaTime;
                    slider.value = Mathf.Lerp(startValue, 0f, Mathf.SmoothStep(0f, 1f, elapsed / playheadResetDuration));
                    yield return null;
                }
                slider.value = 0f;
            }

            bridge.targetScrubSlot = 0;
            bridge.SyncAndRunSimulation();
        }

        // ── Phase / UI lock ─────────────────────────────────────────────

        private void SetPhase(TurnPhase phase)
        {
            turnState.SetPhase(phase);
            bool isPlanning = phase == TurnPhase.Planning;

            if (playButton != null)
            {
                playButton.interactable = isPlanning && (cards.Presenter == null || cards.Presenter.CurrentEnergy >= 0);
            }

            if (planningUiGroup != null)
            {
                planningUiGroup.interactable = isPlanning;
                planningUiGroup.blocksRaycasts = isPlanning;
                planningUiGroup.alpha = isPlanning ? 1f : 0.5f;
            }
        }

        /// <summary>Manual/debug commit (normally called automatically after execution).</summary>
        public void CommitCurrentTurn(Dictionary<CharacterID, CharacterData> explicitFinalStates = null)
        {
            if (commitService == null)
            {
                Debug.LogWarning("[TurnManager] Cannot commit turn: not injected.");
                return;
            }
            commitService.Commit(explicitFinalStates);
        }
    }
}
