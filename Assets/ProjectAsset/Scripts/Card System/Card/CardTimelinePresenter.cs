using System;
using System.Collections.Generic;

namespace ProjectTimeline.Timeline
{
    /// <summary>
    /// Pure C# Presenter acting as the broker between the Card Collection and the Timeline Model.
    /// อัปเกรดระบบ Dynamic Cost Discount คำนวณราคาสุทธิตามจริงจากห่วงโซ่การ์ดบนกระดาน
    /// </summary>
    public class CardTimelinePresenter
    {
        public CardCollectionModel Collection { get; private set; }

        public int MaxEnergy { get; private set; }
        public int CurrentEnergy { get; private set; }

        public event Action<List<RuntimeCardInstance>> OnHandChanged;
        public event Action<int, int> OnEnergyChanged; 

        public CardTimelinePresenter() { }

        public CardTimelinePresenter(CardCollectionModel collection, int maxEnergy)
        {
            Configure(collection, maxEnergy);
        }

        public void Configure(CardCollectionModel collection, int maxEnergy)
        {
            this.Collection = collection ?? throw new ArgumentNullException(nameof(collection));
            this.MaxEnergy = maxEnergy;
            this.CurrentEnergy = maxEnergy;
        }

        public void ResetEnergy()
        {
            CurrentEnergy = MaxEnergy;
            OnEnergyChanged?.Invoke(CurrentEnergy, MaxEnergy);
        }

        public void DrawCards(int amount)
        {
            if (Collection == null) return;
            Collection.DrawCards(amount);
            OnHandChanged?.Invoke(new List<RuntimeCardInstance>(Collection.Hand));
        }

        public void DiscardHand()
        {
            if (Collection == null) return;
            List<RuntimeCardInstance> cardsToDiscard = new List<RuntimeCardInstance>();

            foreach (var card in Collection.Hand)
            {
                if (!card.blueprint.isRetain)
                {
                    cardsToDiscard.Add(card);
                }
            }

            foreach (var card in cardsToDiscard)
            {
                Collection.MoveToDiscard(card);
            }

            OnHandChanged?.Invoke(new List<RuntimeCardInstance>(Collection.Hand));
        }

        private CardDataBlueprint FindBlueprintForAction(string actionId)
        {
            if (Collection == null) return null;

            foreach (var card in Collection.Hand)
            {
                if (card.instanceId == actionId) return card.blueprint;
            }

            foreach (var card in Collection.DiscardPile)
            {
                if (card.instanceId == actionId) return card.blueprint;
            }

            foreach (var card in Collection.Deck)
            {
                if (card.instanceId == actionId) return card.blueprint;
            }

            return null;
        }

        /// <summary>
        /// คำนวณราคาสุทธิของบลูพริ้นต์การ์ด ณ ช่องสล็อตนั้นๆ โดยเช็กย้อนหลังหา ComboConditionEffect
        /// หากจำนวนห่วงโซ่การ์ดของผู้เล่นที่วางติดกันก่อนหน้าถึงเกณฑ์ (requiredComboCount) ให้หักลดค่าร่ายตามค่า energyCostDiscount (ขั้นต่ำคือ 0)
        /// </summary>
        public int CalculateBlueprintRuntimeCost(CardDataBlueprint blueprint, int targetSlot, List<ActionNodeData> playerActions)
        {
            if (blueprint == null) return 0;
            int baseCost = blueprint.energyCost;
            int runtimeCost = baseCost;

            ComboConditionEffect comboCondition = null;
            if (blueprint.actionBlueprint != null && blueprint.actionBlueprint.effects != null)
            {
                comboCondition = blueprint.actionBlueprint.effects.Find(e => e is ComboConditionEffect) as ComboConditionEffect;
            }

            if (comboCondition != null)
            {
                int comboIndex = 1;
                int checkSlot = targetSlot - 1;

                while (checkSlot >= 0)
                {
                    bool hasAction = false;
                    foreach (var act in playerActions)
                    {
                        if (act.startSlot == checkSlot)
                        {
                            hasAction = true;
                            break;
                        }
                    }
                    if (hasAction)
                    {
                        comboIndex++;
                        checkSlot--;
                    }
                    else
                    {
                        break;
                    }
                }

                if (comboIndex >= comboCondition.requiredComboCount)
                {
                    runtimeCost = UnityEngine.Mathf.Max(0, baseCost - comboCondition.energyCostDiscount);
                }
            }

            return runtimeCost;
        }

        /// <summary>
        /// คำนวณราคาสุทธิของแอ็กชัน ณ ช่องสล็อตนั้นๆ โดยเช็กย้อนหลังหา ComboConditionEffect
        /// หากจำนวนห่วงโซ่การ์ดของผู้เล่นที่วางติดกันก่อนหน้าถึงเกณฑ์ (requiredComboCount) ให้หักลดค่าร่ายตามค่า energyCostDiscount (ขั้นต่ำคือ 0)
        /// </summary>
        public int CalculateActionRuntimeCost(ActionNodeData action, int targetSlot, List<ActionNodeData> playerActions)
        {
            if (action == null) return 0;
            int baseCost = action.energyCost;
            CardDataBlueprint blueprint = FindBlueprintForAction(action.id);
            if (blueprint != null)
            {
                baseCost = blueprint.energyCost;
            }
            int runtimeCost = baseCost;

            ComboConditionEffect comboCondition = action.effects.Find(e => e is ComboConditionEffect) as ComboConditionEffect;
            if (comboCondition == null && blueprint != null && blueprint.actionBlueprint != null)
            {
                comboCondition = blueprint.actionBlueprint.effects.Find(e => e is ComboConditionEffect) as ComboConditionEffect;
            }

            if (comboCondition != null)
            {
                int comboIndex = 1;
                int checkSlot = targetSlot - 1;

                while (checkSlot >= 0)
                {
                    bool hasAction = false;
                    foreach (var act in playerActions)
                    {
                        if (act.startSlot == checkSlot)
                        {
                            hasAction = true;
                            break;
                        }
                    }
                    if (hasAction)
                    {
                        comboIndex++;
                        checkSlot--;
                    }
                    else
                    {
                        break;
                    }
                }

                if (comboIndex >= comboCondition.requiredComboCount)
                {
                    runtimeCost = UnityEngine.Mathf.Max(0, baseCost - comboCondition.energyCostDiscount);
                }
            }

            return runtimeCost;
        }

        /// <summary>
        /// ปรับปรุงระบบเล่นการ์ดลงไทม์ไลน์โดยใช้ด่านตรวจวัดพลังงานอิงจากราคาสุทธิหลังหักส่วนลดคอมโบ
        /// </summary>
        public bool TryPlayCardToTimeline(RuntimeCardInstance card, int targetSlot, TimelineModel timeline, List<TimelineActionSetup> currentBoardActions)
        {
            if (card == null || timeline == null) return false;

            bool cardInHand = false;
            foreach (var handCard in Collection.Hand)
            {
                if (handCard.instanceId == card.instanceId)
                {
                    cardInHand = true;
                    break;
                }
            }

            if (!cardInHand) return false;

            // 🎯 จุดปรับปรุงที่ 1: ตรวจเช็กพลังงานขั้นต่ำอิงจากราคาสุทธิที่หักส่วนลดคอมโบแล้ว (ทำให้การ์ดร่ายแพงๆ วางลงช่องได้แม้พลังงานจริงจะเหลือน้อย!)
            int calculatedCost = CalculateBlueprintRuntimeCost(card.blueprint, targetSlot, timeline.playerActions);
            if (CurrentEnergy < calculatedCost)
            {
                UnityEngine.Debug.LogWarning($"[Presenter] พลังงานไม่พอรำการ์ดใบนี้! (ราคาคอมโบสุทธิ: {calculatedCost}, พลังงานปัจจุบัน: {CurrentEnergy})");
                return false;
            }

            if (targetSlot < 0 || targetSlot >= TimelineModel.TIMELINE_SLOTS) return false;

            bool playingIsExclusive = card.blueprint.actionBlueprint.isExclusive;
            if (playingIsExclusive)
            {
                foreach (var existingAction in timeline.playerActions)
                {
                    if (existingAction.startSlot == targetSlot && existingAction.isExclusive) return false;
                }
            }
            else
            {
                int existingFreeActionsCount = 0;
                foreach (var existingAction in timeline.playerActions)
                {
                    if (existingAction.startSlot == targetSlot && !existingAction.isExclusive) existingFreeActionsCount++;
                }
                if (existingFreeActionsCount >= 1) return false;
            }

            // แปลงร่างบลูพริ้นต์ลงบอร์ด
            ActionNodeData timelineAction = card.blueprint.actionBlueprint.Clone();
            timelineAction.id = card.instanceId; 
            timelineAction.startSlot = targetSlot;
            timelineAction.effectiveSlot = targetSlot;
            timelineAction.isExclusive = playingIsExclusive; 
            timelineAction.sourceId = CharacterID.Player; 
            timelineAction.energyCost = calculatedCost; // บันทึกราคาจ่ายจริงฝังติดโหนดไว้

            timeline.playerActions.Add(timelineAction);
            Collection.MoveToDiscard(card);
            OnHandChanged?.Invoke(new List<RuntimeCardInstance>(Collection.Hand));

            timeline.SimulateUpTo(TimelineModel.TIMELINE_SLOTS - 1);
            
            return true;
        }

        public bool TryRecallCardFromTimeline(string cardInstanceId, TimelineModel timeline)
        {
            if (string.IsNullOrEmpty(cardInstanceId) || timeline == null || Collection == null) return false;

            RuntimeCardInstance card = null;
            foreach (var c in Collection.DiscardPile)
            {
                if (c.instanceId == cardInstanceId)
                {
                    card = c;
                    break;
                }
            }

            if (card == null) return false;

            Collection.MoveToHand(card);
            OnHandChanged?.Invoke(new List<RuntimeCardInstance>(Collection.Hand));

            timeline.playerActions.RemoveAll(a => a.id == cardInstanceId);
            timeline.SimulateUpTo(TimelineModel.TIMELINE_SLOTS - 1);
            
            return true;
        }
        
        /// <summary>
        /// 🎯 ระบบซิงค์พลังงานอัจฉริยะ: วิ่งเรียงสล็อตจาก 0 ไป 4 เพื่อคำนวณราคาสุทธิของการ์ดจริงบนบอร์ดซ้ำอีกรอบ ป้องกันตัวบลิดจ์ทำข้อมูลหล่นหาย!
        /// </summary>
        public void SyncEnergyState(TimelineModel timeline)
        {
            if (timeline == null) return;

            // 1. คัดลอก timeline.playerActions มาเรียงลำดับจากสล็อต 0 ไป 4
            List<ActionNodeData> sortedActions = new List<ActionNodeData>(timeline.playerActions);
            sortedActions.Sort((a, b) => a.startSlot.CompareTo(b.startSlot));

            int totalCostSpent = 0;
            List<ActionNodeData> simulatedPlaced = new List<ActionNodeData>();

            // 2. วิ่งลูปคำนวณราคาสุทธิของแต่ละใบย้อนหลังเพื่อสรุปยอดพลังงานรวมคงเหลือสุทธิ
            foreach (var action in sortedActions)
            {
                int costForThisAction = CalculateActionRuntimeCost(action, action.startSlot, simulatedPlaced);
                totalCostSpent += costForThisAction;

                action.energyCost = costForThisAction; // อัปเดตราคาจ่ายจริงฝังติดโหนดไว้
                
                simulatedPlaced.Add(action); // แอดเข้ากล่องจำลองเพื่อส่งต่อเป็นวัตถุดิบคอมโบให้ใบถัดไป
            }
    
            // 3. ปรับยอดพลังงานคงเหลือสุทธิ
            CurrentEnergy = MaxEnergy - totalCostSpent;
            OnEnergyChanged?.Invoke(CurrentEnergy, MaxEnergy);
        }
    }
}