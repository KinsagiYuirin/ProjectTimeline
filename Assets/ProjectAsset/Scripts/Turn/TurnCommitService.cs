using System.Collections.Generic;
using UnityEngine;

namespace ProjectTimeline.Timeline
{
    /// <summary>
    /// Ends a turn: persists combat results as the next baseline, resets hand / energy (with next-turn
    /// rewards), lets the enemy AI plan, wipes the player's timeline and re-simulates at slot 0.
    /// </summary>
    public class TurnCommitService
    {
        private readonly TimelineInspectorBridge bridge;
        private readonly GameplayCardViewManager cards;
        private readonly EnemyAIController enemyAI;
        private readonly TurnState turnState;

        public TurnCommitService(TimelineInspectorBridge bridge, GameplayCardViewManager cards, EnemyAIController enemyAI, TurnState turnState)
        {
            this.bridge = bridge;
            this.cards = cards;
            this.enemyAI = enemyAI;
            this.turnState = turnState;
        }

        /// <param name="finalStates">
        /// Snapshot of the combat results taken before the playhead reset.
        /// Null = fall back to the model's current simulated state (manual / debug use).
        /// </param>
        public void Commit(Dictionary<CharacterID, CharacterData> finalStates = null)
        {
            TimelineModel model = bridge.Model;
            CardTimelinePresenter presenter = cards.Presenter;
            if (model == null || presenter == null)
            {
                Debug.LogWarning("[TurnCommitService] Model or Presenter is not initialized.");
                return;
            }

            ApplyFinalStates(model, finalStates);
            ResetCardsAndEnergy(model, presenter);
            turnState.AdvanceTurn();

            // Enemy AI plans first so it can still read the player's last actions
            enemyAI.CalculateNextTurnActions();

            model.playerActions.Clear();
            bridge.initialTimelineActions.RemoveAll(setup =>
                setup == null ||
                (setup.cardBlueprint != null && setup.cardBlueprint.actionBlueprint != null &&
                 setup.cardBlueprint.actionBlueprint.sourceId == CharacterID.Player));

            bridge.targetScrubSlot = 0;
            bridge.SyncAndRunSimulation();

            Debug.Log($"[TurnCommitService] Turn committed. Now turn {turnState.TurnNumber}.");
        }

        private void ApplyFinalStates(TimelineModel model, Dictionary<CharacterID, CharacterData> finalStates)
        {
            if (finalStates == null || finalStates.Count == 0)
            {
                Debug.LogWarning("[TurnCommitService] No final-state snapshot; using model.simulatedCharacters (may be slot-0 values).");
                finalStates = model.simulatedCharacters;
            }

            foreach (var kvp in finalStates)
            {
                if (model.baselineCharacters.ContainsKey(kvp.Key))
                    model.baselineCharacters[kvp.Key] = kvp.Value.Clone();
            }

            // Persist into the bridge's inspector baseline list too
            var baseline = bridge.baselineCharacters;
            for (int i = 0; i < baseline.Count; i++)
            {
                var data = baseline[i];
                if (data != null &&
                    System.Enum.TryParse(data.id, true, out CharacterID id) &&
                    model.baselineCharacters.TryGetValue(id, out var committed))
                {
                    baseline[i] = committed.Clone();
                }
            }
        }

        private void ResetCardsAndEnergy(TimelineModel model, CardTimelinePresenter presenter)
        {
            presenter.DiscardHand();
            presenter.ResetEnergy();

            if (model.bonusEnergyNextTurn > 0)
            {
                presenter.GrantBonusEnergy(model.bonusEnergyNextTurn);
                model.bonusEnergyNextTurn = 0;
            }

            int drawCount = cards.startingDrawCount;
            if (model.bonusDrawNextTurn > 0)
            {
                drawCount += model.bonusDrawNextTurn;
                model.bonusDrawNextTurn = 0;
            }
            presenter.DrawCards(drawCount);
        }
    }
}
