using System.Collections.Generic;
using ProjectTimeline.VisualEffects;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace ProjectTimeline.Timeline
{
    /// <summary>
    /// View bridge between the timeline MVVM layer and the scene. Syncs Inspector setup into the model,
    /// runs the simulation (also in Edit Mode for previewing) and pushes results to the HUD,
    /// slot visualizers and — while a turn executes — combat feedback.
    /// </summary>
    public class TimelineInspectorBridge : MonoBehaviour
    {
        [Header("Baseline Setup (Start of Turn)")]
        public List<CharacterData> baselineCharacters = new List<CharacterData>()
        {
            new CharacterData("player", "Hero (Player)", 100, 100, 0),
            new CharacterData("enemy", "Goblin Boss (Enemy)", 80, 80, 0)
        };

        [Header("Timeline Actions Setup")]
        [Tooltip("Cards scheduled on the timeline slots (0 to 4).")]
        public List<TimelineActionSetup> initialTimelineActions = new List<TimelineActionSetup>();

        [Header("Simulation Scrubbing Control")]
        [Range(0, 4), Tooltip("Preview the combat outcome up to this slot index.")]
        public int targetScrubSlot = 1;

        /// <summary>
        /// When false, simulation only updates numbers/UI (planning preview) without hit feedback.
        /// TurnManager enables it per slot while executing.
        /// </summary>
        [System.NonSerialized] public bool playCombatFeedback = false;

        [Header("UI")]
        [SerializeField] private Slider playheadSlider;
        [SerializeField] private TMP_Text simulationLogText;
        [SerializeField] private CharacterHudView hud = new CharacterHudView();
        [SerializeField] private TimelineSlotVisualizerSet slots = new TimelineSlotVisualizerSet();
        [SerializeField] private CombatFeedbackView feedback = new CombatFeedbackView();

        private TimelineViewModel viewModel;
        private CameraShakeManager cameraShake;
        private FloatingTextManager floatingText;

        public TimelineViewModel ViewModel => viewModel;
        public Slider PlayheadSlider => playheadSlider;

        /// <summary>The active timeline model (MVVM layers are created on demand).</summary>
        public TimelineModel Model
        {
            get
            {
                if (viewModel == null) InitializeMVVM();
                return viewModel.Model;
            }
        }

        [Inject]
        public void Construct(CameraShakeManager cameraShake, FloatingTextManager floatingText)
        {
            this.cameraShake = cameraShake;
            this.floatingText = floatingText;
        }

        // ── Lifecycle ───────────────────────────────────────────────────

        private void Awake() => InitializeMVVM();

        private void Start()
        {
            if (playheadSlider != null)
            {
                playheadSlider.minValue = 0;
                playheadSlider.maxValue = TimelineModel.TIMELINE_SLOTS - 1;
                playheadSlider.wholeNumbers = true;
                playheadSlider.value = targetScrubSlot;
                playheadSlider.onValueChanged.AddListener(OnPlayheadSliderValueChanged);
            }

            RunSimulation();
        }

        /// <summary>Edit Mode preview: recalculate whenever the Inspector changes.</summary>
        private void OnValidate()
        {
#if UNITY_EDITOR
            if (UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode && !Application.isPlaying) return;
#endif
            if (baselineCharacters == null || initialTimelineActions == null) return;
            RunSimulation();
        }

        [ContextMenu("Force Recalculate")]
        public void ForceRecalculate()
        {
            InitializeMVVM();
            RunSimulation();
        }

        private void InitializeMVVM()
        {
            viewModel = new TimelineViewModel();
            viewModel.OnTimelineUpdated += OnTimelineSimulationUpdated;
        }

        /// <summary>Floating label above a combatant (play mode only).</summary>
        public void Announce(CharacterID who, string label)
        {
            if (Application.isPlaying) feedback.Announce(who, label, floatingText);
        }

        // ── Simulation ──────────────────────────────────────────────────

        /// <summary>Syncs the Inspector lists into the model and simulates up to the playhead.</summary>
        public void SyncAndRunSimulation() => RunSimulation();

        private void RunSimulation()
        {
            if (viewModel == null) InitializeMVVM();
            viewModel.ProcessAndSimulate(baselineCharacters, initialTimelineActions, targetScrubSlot);
        }

        public void OnPlayheadSliderValueChanged(float value)
        {
            targetScrubSlot = Mathf.Clamp((int)value, 0, TimelineModel.TIMELINE_SLOTS - 1);
            RunSimulation();
        }

        private void OnTimelineSimulationUpdated(Dictionary<CharacterID, CharacterData> simulatedCharacters, List<string> logs)
        {
            feedback.ResetColors();
            hud.Render(simulatedCharacters);
            SyncSlider();
            if (simulationLogText != null) simulationLogText.text = string.Join("\n", logs);

            if (playCombatFeedback)
            {
                feedback.Play(viewModel.Model, targetScrubSlot, cameraShake, floatingText);
                slots.Pulse(targetScrubSlot);
            }

            LogToConsole(logs, simulatedCharacters);
            slots.Refresh(viewModel, initialTimelineActions);
        }

        /// <summary>Moves the slider to the playhead without re-triggering its listener.</summary>
        private void SyncSlider()
        {
            if (playheadSlider == null || (int)playheadSlider.value == targetScrubSlot) return;
            playheadSlider.onValueChanged.RemoveListener(OnPlayheadSliderValueChanged);
            playheadSlider.value = targetScrubSlot;
            playheadSlider.onValueChanged.AddListener(OnPlayheadSliderValueChanged);
        }

        private void LogToConsole(List<string> logs, Dictionary<CharacterID, CharacterData> simulatedCharacters)
        {
            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"<b>[Timeline] Recalculated up to Slot {targetScrubSlot}</b>");
            foreach (var log in logs) sb.AppendLine(log);
            sb.AppendLine("---- Characters ----");
            foreach (var c in simulatedCharacters.Values)
                sb.AppendLine($"* {c.name} ({c.id}) -> HP: {c.currentHp}/{c.maxHp} | Shield: {c.shield}");
            Debug.Log(sb.ToString());
        }
    }
}
