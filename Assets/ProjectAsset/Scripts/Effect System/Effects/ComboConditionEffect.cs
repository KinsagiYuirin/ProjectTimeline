using UnityEngine;
using System.Collections.Generic;

namespace ProjectTimeline.Timeline
{
    /// <summary>
    /// Modular CombatEffect that encapsulates conditional combo triggers.
    /// Allows cards to dynamically scale parameters or unlock extra effects (e.g., Delay) based on chain position.
    /// </summary>
    [CreateAssetMenu(fileName = "NewComboCondition", menuName = "Combat/Effects/Combo Condition")]
    public class ComboConditionEffect : CombatEffect
    {
        [Header("Combo Trigger Settings")]
        [Tooltip("ลำดับขั้นต่ำในห่วงโซ่คอมโบที่ต้องการ (เช่น ใส่เลข 3 แปลว่าต้องเป็นการ์ดใบที่ 3 ในแถวรำติดกัน)")]
        public int requiredComboCount = 3;

        [Header("Stat Scaling (การปรับตัวเลขดาเมจ/โล่)")]
        [Tooltip("ตัวคูณดาเมจสุทธิเมื่อคอมโบสำเร็จ (เช่น 1.5)")]
        public float valueMultiplier = 1f;
        [Tooltip("แต้มโบนัสบวกเพิ่มตรงๆ (เช่น +5 แต้ม)")]
        public int valueBonus = 0;

        [Header("Energy Cost Discount")]
        [Tooltip("จำนวนแต้มพลังงานที่จะลดราคาให้ (เช่น การ์ดปกติร่าย 2 หากตั้งค่าวัดตรงนี้เป็น 2 คอสจะลดเหลือ 0 ทันทีเมื่อเงื่อนไขผ่าน!)")]
        public int energyCostDiscount = 1;
        
        [Header("Dynamic Extra Effects (การแถมเอฟเฟกต์พิเศษวงใน)")]
        [Tooltip("หย่อนเอฟเฟกต์สเปเชียลที่ต้องการแถมลงในนี้ได้เลยค่ะ! เช่น ลาก DelayEffect หรือวัตถุแช่แข็งมาใส่ไว้")]
        public List<CombatEffect> extraEffects = new List<CombatEffect>();
        
        public override EffectPhase Phase => EffectPhase.Utility;

        public override void Execute(CharacterID source, CharacterID target, int baseValue, TimelineModel model, int slot, ActionNodeData action, List<string> logs)
        {
            // ปล่อยว่างไว้ค่ะ เพราะลอจิกคอมโบตัวนี้จะถูกดักคำนวณล่วงหน้าในช่วง Pre-Simulation Phase เรียบร้อยแล้ว
        }
    }
}