using ProjectTimeline.VisualEffects;
using UnityEngine;
using UnityEngine.EventSystems;

namespace ProjectTimeline.Timeline
{
    /// <summary>
    /// Component attached to visual timeline slots to detect card drop inputs.
    /// Implements IDropHandler to process dragged card drop events at runtime.
    /// </summary>
    public class TimelineSlotUI : MonoBehaviour, IDropHandler, IPointerEnterHandler, IPointerExitHandler
    {
        [Header("Slot Configuration")]
        [Range(0, 4)]
        [Tooltip("The index of this slot on the timeline (0 to 4).")]
        public int slotIndex;

        [Header("View Reference")]
        [SerializeField]
        [Tooltip("Reference to the gameplay card view manager driving the deck/hand UI.")]
        private GameplayCardViewManager viewManager;

        private TimelineSlotVisualJuice _slotJuice;

        private void Awake()
        {
            _slotJuice = GetComponent<TimelineSlotVisualJuice>();

            // Auto-discover the view manager in the scene if not explicitly assigned
            if (viewManager == null)
            {
#if UNITY_2023_1_OR_NEWER || UNITY_6000_0_OR_NEWER
                viewManager = FindFirstObjectByType<GameplayCardViewManager>();
#else
                viewManager = FindObjectOfType<GameplayCardViewManager>();
#endif
            }
        }
        
        /// <summary>
        /// Triggered by Unity's EventSystem when an object is dropped on this slot UI component.
        /// </summary>
        public void OnDrop(PointerEventData eventData)
        {
            if (_slotJuice != null) _slotJuice.SetHoverState(false);

            if (eventData == null || eventData.pointerDrag == null) return;

            // Attempt to retrieve the card item script from the dragged object
            GameplayCardItem draggedCard = eventData.pointerDrag.GetComponent<GameplayCardItem>();
            if (draggedCard != null && viewManager != null)
            {
                // Attempt to play the card to this slot index
                bool success = viewManager.PlayCardToSlot(draggedCard, slotIndex);
                if (success)
                {
                    // Card was successfully played. ViewManager handles destroying the card.
                }
                else
                {
                    // Play failed (e.g. not enough energy). Snap the card back to the hand.
                    draggedCard.ReturnToHand();
                }
            }
        }

        /// <summary>
        /// Triggered when the drag pointer enters this slot's bounds.
        /// Calculates the dynamic combo discounted cost and updates the card UI preview.
        /// </summary>
        public void OnPointerEnter(PointerEventData eventData)
        {
            if (eventData == null || eventData.pointerDrag == null) return;

            GameplayCardItem draggedCard = eventData.pointerDrag.GetComponent<GameplayCardItem>();
            if (draggedCard != null && draggedCard.IsDragging && viewManager != null)
            {
                var presenter = viewManager.Presenter;
                var timeline = viewManager.TimelineModel;

                if (presenter != null && timeline != null && draggedCard.CardInstance != null && draggedCard.CardInstance.blueprint != null)
                {
                    int netCost = presenter.CalculateBlueprintRuntimeCost(
                        draggedCard.CardInstance.blueprint, 
                        slotIndex, 
                        timeline.playerActions
                    );
                    draggedCard.UpdateCostDisplay(netCost);

                    bool canAfford = presenter.CurrentEnergy >= netCost;
                    if (_slotJuice != null) _slotJuice.SetHoverState(true, canAfford);
                }
            }
        }

        /// <summary>
        /// Triggered when the drag pointer exits this slot's bounds.
        /// Resets the card UI preview back to its default state.
        /// </summary>
        public void OnPointerExit(PointerEventData eventData)
        {
            if (_slotJuice != null) _slotJuice.SetHoverState(false);

            if (eventData == null || eventData.pointerDrag == null) return;

            GameplayCardItem draggedCard = eventData.pointerDrag.GetComponent<GameplayCardItem>();
            if (draggedCard != null)
            {
                draggedCard.ResetCostDisplay();
            }
        }
    }
}
