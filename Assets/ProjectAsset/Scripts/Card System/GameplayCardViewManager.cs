using UnityEngine;
using TMPro;
using System.Collections.Generic;
using VContainer;
using VContainer.Unity;

namespace ProjectTimeline.Timeline
{
    /// <summary>
    /// View component (MVP) managing the visual player Hand interface.
    /// Spawns card prefab instances, displays active energy levels, 
    /// and delegates card play interactions to the CardTimelinePresenter broker.
    /// </summary>
    public class GameplayCardViewManager : MonoBehaviour
    {
        [Header("Deck Configuration")]
        [Tooltip("The starting list of card blueprints in the player's deck.")]
        public List<CardDataBlueprint> startingDeck = new List<CardDataBlueprint>();

        [Tooltip("Max energy/AP available to the player at turn start.")]
        public int maxEnergy = 3;

        [Tooltip("Number of cards to draw at the start of the turn.")]
        public int startingDrawCount = 3;

        [Header("UI Component Bindings")]
        [SerializeField] private GameObject cardPrefab;
        [SerializeField] private Transform handPanel;
        [SerializeField] private TMP_Text energyText;

        private TimelineInspectorBridge timelineBridge;
        private IObjectResolver resolver;

        // Core MVP references
        private CardCollectionModel collection;
        private CardTimelinePresenter presenter;

        public CardCollectionModel Collection => collection;
        public CardTimelinePresenter Presenter => presenter;
        public TimelineModel TimelineModel => timelineBridge != null && timelineBridge.ViewModel != null ? timelineBridge.ViewModel.Model : null;

        [Inject]
        public void Construct(TimelineInspectorBridge timelineBridge, IObjectResolver resolver)
        {
            this.timelineBridge = timelineBridge;
            this.resolver = resolver;
        }

        private void Awake()
        {
            InitializeMVP();
        }

        public void InitializeMVP()
        {
            collection = new CardCollectionModel();
            presenter = new CardTimelinePresenter(collection, maxEnergy);

            presenter.OnHandChanged += OnHandChanged;
            presenter.OnEnergyChanged += OnEnergyChanged;

            collection.InitializeDeck(startingDeck);
            presenter.ResetEnergy();
            presenter.DrawCards(startingDrawCount);
        }

        private void OnDestroy()
        {
            if (presenter != null)
            {
                presenter.OnHandChanged -= OnHandChanged;
                presenter.OnEnergyChanged -= OnEnergyChanged;
            }
        }

        private void OnHandChanged(List<RuntimeCardInstance> currentHand)
        {
            if (handPanel == null) return;

            Dictionary<string, GameplayCardItem> existingUI = new Dictionary<string, GameplayCardItem>();
            foreach (Transform child in handPanel)
            {
                if (child != null)
                {
                    GameplayCardItem cardItem = child.GetComponent<GameplayCardItem>();
                    if (cardItem != null && cardItem.CardInstance != null)
                    {
                        existingUI[cardItem.CardInstance.instanceId] = cardItem;
                    }
                }
            }

            HashSet<string> currentHandIds = new HashSet<string>();
            foreach (var card in currentHand)
            {
                currentHandIds.Add(card.instanceId);
            }

            List<string> idsToRemove = new List<string>();
            foreach (var kvp in existingUI)
            {
                if (!currentHandIds.Contains(kvp.Key))
                {
                    idsToRemove.Add(kvp.Key);
                }
            }

            foreach (var id in idsToRemove)
            {
                GameplayCardItem itemToDestroy = existingUI[id];
                itemToDestroy.transform.SetParent(null); 
                Destroy(itemToDestroy.gameObject);
                existingUI.Remove(id);
            }

            for (int i = 0; i < currentHand.Count; i++)
            {
                var cardInstance = currentHand[i];

                if (existingUI.TryGetValue(cardInstance.instanceId, out GameplayCardItem existingCard))
                {
                    existingCard.transform.SetSiblingIndex(i);
                }
                else
                {
                    if (cardPrefab != null)
                    {
                        // Spawn through the container so the card gets its dependencies injected
                        GameObject cardObj = resolver != null ? resolver.Instantiate(cardPrefab, handPanel) : Instantiate(cardPrefab, handPanel);
                        GameplayCardItem newCardItem = cardObj.GetComponent<GameplayCardItem>();
                        if (newCardItem != null)
                        {
                            newCardItem.Setup(cardInstance);
                            newCardItem.transform.SetSiblingIndex(i);
                        }
                    }
                }
            }

            var layoutManager = handPanel.GetComponent<HandCardLayoutManager>();
            if (layoutManager != null)
            {
                layoutManager.UpdateLayout();
            }
        }

        private void OnEnergyChanged(int current, int max)
        {
            if (energyText != null)
            {
                energyText.text = $"Energy: {current} / {max}";
            }
        }

        /// <summary>
        /// Handles resetting card visual cost states when drag cancels or finishes outside slots.
        /// </summary>
        public void HandleCancelDrag(GameplayCardItem cardItem)
        {
            if (cardItem != null)
            {
                cardItem.ResetCostDisplay();
            }
        }

        /// <summary>
        /// คำสั่งปล่อยเมาส์ดรอปการ์ดลงช่องสล็อต พร้อมระบบสแกนตรวจสอบคอมโบลดค่าร่าย Real-time
        /// </summary>
        public bool PlayCardToSlot(GameplayCardItem cardItem, int slot)
        {
            if (cardItem == null || timelineBridge == null || timelineBridge.ViewModel == null) return false;

            TimelineViewModel timelineVM = timelineBridge.ViewModel;

            bool success = presenter.TryPlayCardToTimeline(cardItem.CardInstance, slot, timelineVM.Model, timelineBridge.initialTimelineActions);
            if (success)
            {
                cardItem.IsPlayed = true;

                var playedAction = timelineVM.Model.playerActions.Find(a => a.id == cardItem.CardInstance.instanceId);
                if (playedAction != null)
                {
                    timelineBridge.initialTimelineActions.Add(new TimelineActionSetup
                    {
                        cardBlueprint = cardItem.CardInstance.blueprint,
                        startSlot = slot,
                        runtimeInstanceId = cardItem.CardInstance.instanceId
                    });
                }

                timelineBridge.SyncAndRunSimulation();
                presenter.SyncEnergyState(timelineVM.Model);
                Destroy(cardItem.gameObject);
            }
            else
            {
                cardItem.ResetCostDisplay();
            }

            return success;
        }

        /// <summary>
        /// คำสั่งดึงการ์ดคืนจากช่องไทม์ไลน์กลับขึ้นสู่มือผู้เล่นอย่างปลอดภัยผ่าน ViewModel
        /// </summary>
        public void RecallCardFromSlot(string cardInstanceId)
        {
            if (string.IsNullOrEmpty(cardInstanceId) || presenter == null || timelineBridge == null || timelineBridge.ViewModel == null)
            {
                return;
            }

            TimelineViewModel timelineVM = timelineBridge.ViewModel;

            bool success = presenter.TryRecallCardFromTimeline(cardInstanceId, timelineVM.Model);

            if (!success)
            {
                Debug.LogWarning($"[GameplayCardViewManager] Recall failed for card id '{cardInstanceId}'.");
                return;
            }

            timelineBridge.initialTimelineActions.RemoveAll(a => a.runtimeInstanceId == cardInstanceId);

            timelineBridge.SyncAndRunSimulation();
            presenter.SyncEnergyState(timelineVM.Model);

            Debug.Log($"[GameplayCardViewManager] Card '{cardInstanceId}' successfully recalled to hand via ViewModel.");
        }
    }
}