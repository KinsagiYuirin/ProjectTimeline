using UnityEngine;

namespace ProjectTimeline.Timeline
{
    /// <summary>
    /// Damage modifiers in one place so normal hits and Clash use identical math.
    /// Order: base -> Weak (attacker) -> Vulnerable (defender) -> shield -> HP.
    /// </summary>
    public static class DamageRules
    {
        public const float WeakMultiplier = 0.75f;
        public const float VulnerableMultiplier = 1.5f;

        public static bool HasActive(CharacterData c, StatusEffectType type)
        {
            if (c?.statusEffects == null) return false;
            var s = c.statusEffects.Find(x => x.effectType == type);
            return s != null && s.duration > 0;
        }

        /// <summary>Attacker side: Weak reduces outgoing damage.</summary>
        public static int ApplyOutgoing(CharacterData source, int damage)
        {
            if (HasActive(source, StatusEffectType.Weak)) damage = Mathf.Max(0, Mathf.RoundToInt(damage * WeakMultiplier));
            return damage;
        }

        /// <summary>Defender side: Vulnerable increases incoming direct damage.</summary>
        public static int ApplyIncoming(CharacterData target, int damage)
        {
            if (HasActive(target, StatusEffectType.Vulnerable)) damage = Mathf.RoundToInt(damage * VulnerableMultiplier);
            return damage;
        }

        public static int Modify(CharacterData source, CharacterData target, int damage)
            => ApplyIncoming(target, ApplyOutgoing(source, damage));
    }
}
