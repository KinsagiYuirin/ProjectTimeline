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
            Collection.DiscardHand();
            OnHandChanged?.Invoke(new List<RuntimeCardInstance>(Collection.Hand));
        }

        /// <summary>
        /// 🔥 ฟังก์ชันทองคำ: คำนวณค่าร่ายสุทธิของการ์ด ณ ช่องสล็อตนั้นๆ โดยอ้างอิงจากสายคอมโบที่วางเรียงอยู่ก่อนหน้าแบบ Real-time
        /// </summary>
        public int CalculateCardRuntimeCost(CardDataBlueprint blueprint, int targetSlot, List<TimelineActionSetup> currentBoardActions)
        {
            int runtimeCost = blueprint.energyCost;

            // ค้นหาเงื่อนไขคอมโบที่แนบอยู่ในการ์ดใบนี้
            ComboConditionEffect comboCondition = blueprint.actionBlueprint.effects.Find(e => e is ComboConditionEffect) as ComboConditionEffect;
            if (comboCondition != null)
            {
                int comboIndex = 1;
                int checkSlot = targetSlot - 1;

                // สร้างชุดข้อมูลพิกัดช่องสล็อตของผู้เล่นที่มีการ์ดวางจองพื้นที่ไว้แล้ว
                HashSet<int> occupiedSlots = new HashSet<int>();
                foreach (var act in currentBoardActions)
                {
                    occupiedSlots.Add(act.startSlot);
                }

                // สแกนถอยหลังเพื่อนับสายคอมโบต่อเนื่อง
                while (checkSlot >= 0 && occupiedSlots.Contains(checkSlot))
                {
                    comboIndex++;
                    checkSlot--;
                }

                // หากตำแหน่งรำไพ่ ณ ช่องสล็อตนี้ บรรลุเงื่อนไขคอมโบ ให้ทำการหักลดค่าร่ายทันที!
                if (comboIndex >= comboCondition.requiredComboCount)
                {
                    runtimeCost = UnityEngine.Mathf.Max(0, runtimeCost - comboCondition.energyCostDiscount);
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
            int calculatedCost = CalculateCardRuntimeCost(card.blueprint, targetSlot, currentBoardActions);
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
        public void SyncEnergyState(List<TimelineActionSetup> initialActions)
        {
            // 1. เรียงลำดับการวางการ์ดจากซ้ายไปขวา (สล็อต 0 ไป 4) เพื่อให้การนับห่วงโซ่คอมโบแม่นยำตามลำดับเวลา
            List<TimelineActionSetup> sortedActions = new List<TimelineActionSetup>(initialActions);
            sortedActions.Sort((a, b) => a.startSlot.CompareTo(b.startSlot));

            int totalCostSpent = 0;
            List<TimelineActionSetup> simulatedPlaced = new List<TimelineActionSetup>();

            // 2. วิ่งจำลองลูปวางไพ่ทีละใบกลางอากาศเพื่อสรุปยอดค่าร่ายสุทธิหลังหักลบส่วนลดทั้งหมด
            foreach (var actionSetup in sortedActions)
            {
                int costForThisCard = CalculateCardRuntimeCost(actionSetup.cardBlueprint, actionSetup.startSlot, simulatedPlaced);
                totalCostSpent += costForThisCard;
                
                simulatedPlaced.Add(actionSetup); // แอดเข้ากล่องจำลองเพื่อส่งต่อเป็นวัตถุดิบคอมโบให้ใบถัดไป
            }
    
            // 3. ปรับยอดพลังงานคงเหลือสุทธิ
            CurrentEnergy = MaxEnergy - totalCostSpent;
            OnEnergyChanged?.Invoke(CurrentEnergy, MaxEnergy);
        }
    }
}