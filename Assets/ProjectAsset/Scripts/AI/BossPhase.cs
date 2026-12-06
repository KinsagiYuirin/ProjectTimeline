using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectTimeline.Timeline
{
    /// <summary>A status the boss gives itself when entering a phase.</summary>
    [Serializable]
    public class StatusGrant
    {
        public StatusEffectSO status;
        [Min(1)] public int duration = 2;
        [Min(1)] public int intensity = 1;
    }

    /// <summary>
    /// A boss phase: entered once (permanently) when the boss HP ratio drops to <see cref="enterAtHpRatio"/>.
    /// Replaces the AI rules / fallback pool and can buff the boss on entry.
    /// </summary>
    [Serializable]
    public class BossPhase
    {
        public string phaseName = "Phase 2";

        [Range(0f, 1f), Tooltip("Entered when HP / MaxHP is at or below this (0.5 = 50%). Checked when the boss plans its turn.")]
        public float enterAtHpRatio = 0.5f;

        [Header("Behaviour (empty = keep the previous phase's)")]
        public List<AIRule> rules = new List<AIRule>();
        public List<CardDataBlueprint> fallbackCardPool = new List<CardDataBlueprint>();

        [Header("On Enter")]
        [Min(0)] public int gainShield;
        [Min(0)] public int heal;
        public List<StatusGrant> selfStatuses = new List<StatusGrant>();

        /// <summary>Applies the entry buffs to the boss. Returns a short summary for logs/UI.</summary>
        public string ApplyOnEnter(CharacterData boss)
        {
            if (boss == null) return "";
            var parts = new List<string>();

            if (gainShield > 0) { boss.AddShield(gainShield); parts.Add($"+{gainShield} shield"); }
            if (heal > 0)
            {
                int before = boss.currentHp;
                boss.currentHp = Mathf.Min(boss.maxHp, boss.currentHp + heal);
                parts.Add($"+{boss.currentHp - before} HP");
            }
            if (selfStatuses != null)
            {
                foreach (var g in selfStatuses)
                {
                    if (g?.status == null || ShelvedMechanics.IsShelved(g.status.effectType)) continue;
                    boss.ApplyStatus(g.status, g.duration, g.intensity);
                    parts.Add(g.status.displayName);
                }
            }
            return string.Join(", ", parts);
        }
    }

    /// <summary>
    /// Remembers the deepest phase reached (phases never revert, even if the boss heals).
    /// Index -1 = base behaviour (profile rules).
    /// </summary>
    public class BossPhaseTracker
    {
        public int CurrentIndex { get; private set; } = -1;

        public void Reset() => CurrentIndex = -1;

        /// <summary>Advances through every phase whose threshold is reached; returns the newly entered phases in order.</summary>
        public List<BossPhase> Advance(EnemyAIProfileSO profile, CharacterData boss)
        {
            var entered = new List<BossPhase>();
            if (profile?.phases == null || boss == null || boss.maxHp <= 0) return entered;

            float ratio = (float)boss.currentHp / boss.maxHp;
            for (int i = CurrentIndex + 1; i < profile.phases.Count; i++)
            {
                var phase = profile.phases[i];
                if (phase == null || ratio > phase.enterAtHpRatio) break; // ordered: stop at the first not reached
                CurrentIndex = i;
                entered.Add(phase);
            }
            return entered;
        }
    }
}
