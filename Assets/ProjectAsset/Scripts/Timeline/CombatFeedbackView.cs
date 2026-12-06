using System;
using System.Collections.Generic;
using PrimeTween;
using ProjectAsset.Scripts.Util;
using ProjectTimeline.VisualEffects;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ProjectTimeline.Timeline
{
    /// <summary>
    /// Hit feedback for the slot being resolved: sprite flashes, floating numbers, Clash text, camera shake.
    /// Only played while a turn executes (never during planning previews).
    /// </summary>
    [Serializable]
    public class CombatFeedbackView
    {
        [Header("Avatars")]
        public SpriteRenderer playerSpriteRenderer;
        public SpriteRenderer enemySpriteRenderer;

        [Tooltip("Fallback popup when the target has no SpriteRenderer.")]
        public GameObject damagePopupPrefab;

        [Header("Flash")]
        public Color attackFlashColor = new Color(1f, 0.5f, 0f, 1f);
        public Color damageFlashColor = Color.red;
        public Color shieldFlashColor = Color.cyan;
        public Color delayFlashColor = Color.yellow;
        public float flashDuration = 0.3f;

        private const int HeavyHitThreshold = 15;

        public void ResetColors()
        {
            if (playerSpriteRenderer != null) playerSpriteRenderer.color = Color.white;
            if (enemySpriteRenderer != null) enemySpriteRenderer.color = Color.white;
        }

        public void Play(TimelineModel model, int slot, CameraShakeManager shake, FloatingTextManager text)
        {
            if (model == null) return;
            var actions = model.simulatedActions;

            bool isClash = IsClash(actions, slot);
            if (isClash)
            {
                text?.SpawnClash(ClashPosition());
                shake?.ShakeHeavy();
            }

            foreach (var barrier in model.barrierEvents)
            {
                if (barrier.slot != slot) continue;
                Announce(barrier.target, "PHASE BARRIER", text);
                shake?.ShakeMedium();
            }

            var targets = new List<CharacterID>();
            foreach (var action in actions)
            {
                if (action.effectiveSlot != slot || action.effects == null) continue;
                SpriteRenderer source = RendererFor(action.sourceId);

                foreach (var entry in action.effects)
                {
                    if (entry?.effect == null) continue;

                    targets.Clear();
                    entry.ResolveTargets(action.sourceId, model, targets);
                    foreach (var targetId in targets)
                    {
                        PlayEntry(entry, source, RendererFor(targetId), isClash, shake, text);
                    }
                }
            }
        }

        private void PlayEntry(EffectEntry entry, SpriteRenderer source, SpriteRenderer target, bool isClash,
                               CameraShakeManager shake, FloatingTextManager text)
        {
            int value = entry.value;
            Vector3 textPos = target != null ? target.transform.position + Vector3.up * 0.8f : Vector3.zero;

            switch (entry.effect)
            {
                case DamageEffect _:
                    Flash(source, attackFlashColor);
                    Flash(target, damageFlashColor);
                    if (target != null)
                    {
                        bool heavy = value >= HeavyHitThreshold;
                        text?.SpawnDamage(textPos, value, heavy);
                        if (!isClash)
                        {
                            if (heavy) shake?.ShakeMedium();
                            else shake?.ShakeLight();
                        }
                    }
                    else if (damagePopupPrefab != null)
                    {
                        Vector3 pos = source != null ? source.transform.position + Vector3.up : Vector3.zero;
                        Object.Instantiate(damagePopupPrefab, pos, Quaternion.identity).GetComponent<DamagePopup>()?.Setup(value);
                    }
                    break;

                case ShieldEffect _:
                    Flash(target, shieldFlashColor);
                    if (target != null) text?.SpawnShield(textPos, value);
                    break;

                case DelayEffect _:
                    Flash(target, delayFlashColor);
                    break;

                case HealEffect _:
                    Flash(target, shieldFlashColor);
                    if (target != null) text?.SpawnHeal(textPos, value);
                    break;

                case ApplyStatusEffect applyStatus:
                    Flash(target, delayFlashColor);
                    if (target != null) text?.SpawnStatus(textPos, applyStatus.status != null ? applyStatus.status.displayName : "STATUS");
                    break;
            }
        }

        private static bool IsClash(List<ActionNodeData> actions, int slot)
        {
            bool player = false, enemy = false;
            foreach (var a in actions)
            {
                if (a.effectiveSlot != slot || !a.HasEffect<DamageEffect>()) continue;
                if (a.sourceId == CharacterID.Player) player = true;
                if (a.sourceId == CharacterID.Enemy) enemy = true;
            }
            return player && enemy;
        }

        private Vector3 ClashPosition()
        {
            if (playerSpriteRenderer != null && enemySpriteRenderer != null)
                return Vector3.Lerp(playerSpriteRenderer.transform.position, enemySpriteRenderer.transform.position, 0.5f) + Vector3.up * 0.5f;
            if (playerSpriteRenderer != null)
                return playerSpriteRenderer.transform.position + Vector3.right * 1.5f;
            return Vector3.zero;
        }

        /// <summary>Shows a short label (e.g. a boss phase name) above a combatant.</summary>
        public void Announce(CharacterID who, string label, FloatingTextManager text)
        {
            if (text == null || string.IsNullOrEmpty(label)) return;
            var r = RendererFor(who);
            Vector3 pos = r != null ? r.transform.position + Vector3.up * 1.4f : Vector3.zero;
            text.SpawnCustom(pos, label, new Color(1f, 0.35f, 0.9f), 1.3f);
        }

        private SpriteRenderer RendererFor(CharacterID id)
        {
            if (id == CharacterID.Player) return playerSpriteRenderer;
            if (id == CharacterID.Enemy) return enemySpriteRenderer;
            return null;
        }

        private void Flash(SpriteRenderer renderer, Color color)
        {
            if (renderer == null) return;

            if (!Application.isPlaying)
            {
                renderer.color = color;
                return;
            }

            Tween.StopAll(onTarget: renderer);
            Tween.Color(renderer, startValue: color, endValue: Color.white, duration: flashDuration);
        }
    }
}
