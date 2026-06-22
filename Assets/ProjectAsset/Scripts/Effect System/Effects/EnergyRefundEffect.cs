// ตัวอย่างแนวคิดสคริปต์ใหม่: EnergyRefundEffect.cs
using UnityEngine;
using System.Collections.Generic;

namespace ProjectTimeline.Timeline
{
    [CreateAssetMenu(fileName = "New Energy Refund Effect", menuName = "Combat/Effects/Energy Refund")]
    public class EnergyRefundEffect : CombatEffect
    {
        public int refundAmount = 1;

        public override EffectPhase Phase => EffectPhase.Utility;
        public override void Execute(CharacterID source, CharacterID target, int baseValue, TimelineModel model, int slot, ActionNodeData action, List<string> logs)
        {
            // ในระบบจำลองคำนวณเทิร์น (Simulation) เราสามารถบันทึก Log หรือปรับแต้มจำลองได้ตรงนี้
            logs.Add($"     * [Combo Effect] {action.id} คืนพลังงานให้ผู้เล่น {refundAmount} แต้มสำเร็จ!");
            // คืนค่ากลับไปที่ตัวจัดการทรัพยากรหลักในแมตช์จริงผ่านการยิง Event หรือเรียกตรงไปที่เลเยอร์ควบคุมเกมเพลย์
        }
    }
}