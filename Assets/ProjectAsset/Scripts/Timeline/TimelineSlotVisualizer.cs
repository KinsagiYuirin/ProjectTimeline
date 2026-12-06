using UnityEngine;
using System.Collections.Generic;
using VContainer;
using VContainer.Unity;

namespace ProjectTimeline.Timeline
{
    /// <summary>
    /// Visual component attached to each of the 5 visual timeline slots.
    /// อัปเกรดระบบจัดสรรข้อมูลหน้าจอแบบดึงตรงจากแหล่งอ้างอิง ป้องกันบั๊กชื่อการ์ดกลืนกันเอง
    /// </summary>
    public class TimelineSlotVisualizer : MonoBehaviour
    {
        [Header("Slot Configuration")]
        [Tooltip("The chronological slot index this visualizer represents (0 to 4).")]
        [Range(0, 4)]
        public int slotIndex;

        [Header("Prefab & Spawning Config")]
        [SerializeField] private GameObject playedCardIconPrefab;
        [SerializeField] private Transform mainActionContainer;
        [SerializeField] private Transform freeActionContainer;

        private IObjectResolver resolver;

        /// <summary>Injected at runtime; null in Edit Mode previews (icons are then spawned without injection).</summary>
        [Inject]
        public void Construct(IObjectResolver resolver)
        {
            this.resolver = resolver;
        }

        private void Awake()
        {
            if (mainActionContainer == null) mainActionContainer = transform;
            if (freeActionContainer == null) freeActionContainer = transform;
        }

        private void ClearContainer(Transform container)
        {
            if (container == null) return;
            List<Transform> childrenToDestroy = new List<Transform>();
            foreach (Transform child in container)
            {
                if (child != null) childrenToDestroy.Add(child);
            }
            foreach (var child in childrenToDestroy)
            {
                if (Application.isPlaying) Destroy(child.gameObject);
                else DestroyImmediate(child.gameObject);
            }
        }
        
        /// <summary>
        /// รีเฟรชหน้าจอแสดงผลสล็อตเวลา ดึงชื่อและรูปไอคอนตรงจากต้นฉบับ ไม่ซ้ำซ้อน ไม่เดาสุ่ม
        /// </summary>
        public void RefreshSlot(List<ActionNodeData> actions, List<TimelineActionSetup> inspectorSetups = null)
        {
            ClearContainer(mainActionContainer);
            ClearContainer(freeActionContainer);

            if (playedCardIconPrefab == null || actions == null) return;

            List<ActionNodeData> slotActions = actions.FindAll(a => a.effectiveSlot == slotIndex);

            foreach (var action in slotActions)
            {
                if (action == null) continue;

                Transform parentContainer = action.isExclusive ? mainActionContainer : freeActionContainer;
                GameObject iconObj = resolver != null && Application.isPlaying
                    ? resolver.Instantiate(playedCardIconPrefab, parentContainer)
                    : Instantiate(playedCardIconPrefab, parentContainer);
                PlayedCardIconUI iconUI = iconObj.GetComponent<PlayedCardIconUI>();
                if (iconUI == null) continue;

                string displayName = "";
                Sprite displayIcon = null;
                bool foundInfo = false;

                if (inspectorSetups != null)
                {
                    var setup = inspectorSetups.Find(s => s != null && s.runtimeInstanceId == action.id);
                    if (setup != null && setup.cardBlueprint != null)
                    {
                        displayName = setup.cardBlueprint.cardName;
                        displayIcon = setup.cardBlueprint.icon;
                        foundInfo = true;
                    }
                }

                if (!foundInfo)
                {
                    displayName = action.sourceId == CharacterID.Player 
                        ? $"Player {action.actionType}" 
                        : $"Enemy {action.actionType} ({action.PrimaryValue})";
                }

                bool playerOwned = action.sourceId == CharacterID.Player;
                iconUI.Setup(displayName, displayIcon, action.id, playerOwned, action.cardSpeed);
            }
        }
    }
}