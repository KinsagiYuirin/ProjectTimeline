using System;
using System.Collections.Generic;
using System.Linq;
using ProjectTimeline.Timeline;
using UnityEditor;
using UnityEngine;

namespace ProjectTimeline.EditorTools
{
    /// <summary>Pure helpers behind the Card Library window (summaries, ids, validation, create/duplicate).</summary>
    public static class CardLibraryUtil
    {
        public const string PlayerFolder = "Assets/ProjectAsset/Cards/Player";
        public const string EnemyFolder = "Assets/ProjectAsset/Cards/Enemy";
        public const int FirstPlayerId = 1;
        public const int FirstEnemyId = 100;

        // ── Loading ─────────────────────────────────────────────────────

        public static List<CardDataBlueprint> LoadAllCards()
        {
            var result = new List<CardDataBlueprint>();
            foreach (string guid in AssetDatabase.FindAssets("t:CardDataBlueprint"))
            {
                var card = AssetDatabase.LoadAssetAtPath<CardDataBlueprint>(AssetDatabase.GUIDToAssetPath(guid));
                if (card != null) result.Add(card);
            }
            return result;
        }

        public static CharacterID OwnerOf(CardDataBlueprint card)
            => card != null && card.actionBlueprint != null ? card.actionBlueprint.sourceId : CharacterID.Player;

        // ── Summaries ───────────────────────────────────────────────────

        public static string EffectName(CombatEffect effect)
        {
            if (effect == null) return "(none)";
            string n = effect.GetType().Name;
            if (n.EndsWith("Effect") && n.Length > 6) n = n.Substring(0, n.Length - 6);
            return ObjectNames.NicifyVariableName(n);
        }

        public static string DescribeEntry(EffectEntry e)
        {
            if (e == null) return "(empty)";
            string target = e.target != null ? e.target.Describe() : "(no target)";
            if (e.effect is ApplyStatusEffect s)
            {
                string status = s.status != null ? s.status.displayName : "(no status)";
                int intensity = s.useEntryValueAsIntensity ? e.value : s.intensity;
                return $"{status} {intensity} ({s.duration}t) → {target}";
            }
            return $"{EffectName(e.effect)} {e.value} → {target}";
        }

        public static string DescribeEffects(CardDataBlueprint card)
        {
            var effects = card?.actionBlueprint?.effects;
            if (effects == null || effects.Count == 0) return "-";
            return string.Join(", ", effects.Select(DescribeEntry));
        }

        public static string DescribeRule(ConditionalRule r)
        {
            if (r == null) return "(empty)";
            var parts = new List<string>();
            if (!Mathf.Approximately(r.valueMultiplier, 1f)) parts.Add($"x{r.valueMultiplier:0.##}");
            if (r.valueBonus != 0) parts.Add(r.valueBonus > 0 ? $"+{r.valueBonus}" : r.valueBonus.ToString());
            if (r.energyCostDiscount != 0) parts.Add($"cost -{r.energyCostDiscount}");
            if (r.extraEffects != null && r.extraEffects.Count > 0)
                parts.Add("+[" + string.Join(", ", r.extraEffects.Select(DescribeEntry)) + "]");
            if (parts.Count == 0) parts.Add("no change");

            string cond = r.condition != null ? r.condition.Describe().Replace(" >= ", "≥") : "(no condition)";
            return $"{cond}: {string.Join(", ", parts)}{(r.stopIfMet ? " ⏹" : "")}";
        }

        public static string DescribeRules(CardDataBlueprint card)
        {
            var rules = card?.actionBlueprint?.rules;
            if (rules == null || rules.Count == 0) return "-";
            return string.Join(" | ", rules.Select(DescribeRule));
        }

        // ── Ids ─────────────────────────────────────────────────────────

        public static int NextId(IEnumerable<CardDataBlueprint> cards, CharacterID owner)
        {
            int max = (owner == CharacterID.Enemy ? FirstEnemyId : FirstPlayerId) - 1;
            foreach (var c in cards)
            {
                if (c == null || OwnerOf(c) != owner) continue;
                if (int.TryParse(c.cardId, out int id)) max = Math.Max(max, id);
            }
            return max + 1;
        }

        public static HashSet<string> FindDuplicateIds(IEnumerable<CardDataBlueprint> cards)
        {
            return new HashSet<string>(cards
                .Where(c => c != null && !string.IsNullOrWhiteSpace(c.cardId))
                .GroupBy(c => c.cardId.Trim())
                .Where(g => g.Count() > 1)
                .Select(g => g.Key));
        }

        // ── Validation ──────────────────────────────────────────────────

        private static readonly HashSet<Type> NeedsPositiveValue = new HashSet<Type>
        {
            typeof(DamageEffect), typeof(ShieldEffect), typeof(HealEffect),
            typeof(DrawCardEffect), typeof(EnergyRefundEffect), typeof(DelayEffect)
        };

        public static List<string> Validate(CardDataBlueprint card, HashSet<string> duplicateIds)
        {
            var issues = new List<string>();
            if (card == null) { issues.Add("Missing asset"); return issues; }

            if (string.IsNullOrWhiteSpace(card.cardName)) issues.Add("No card name");
            if (string.IsNullOrWhiteSpace(card.cardId)) issues.Add("No card id");
            else if (duplicateIds != null && duplicateIds.Contains(card.cardId.Trim())) issues.Add($"Duplicate card id '{card.cardId}'");
            if (card.energyCost < 0) issues.Add("Negative energy cost");

            var node = card.actionBlueprint;
            if (node == null) { issues.Add("No action blueprint"); return issues; }
            if (node.effects == null || node.effects.Count == 0) issues.Add("No effects");

            if (node.effects != null)
                for (int i = 0; i < node.effects.Count; i++) CheckEntry(node.effects[i], $"Effect #{i + 1}", issues);

            if (node.rules != null)
            {
                for (int i = 0; i < node.rules.Count; i++)
                {
                    var r = node.rules[i];
                    if (r == null) { issues.Add($"Rule #{i + 1} is empty"); continue; }
                    if (r.condition == null) issues.Add($"Rule #{i + 1} has no condition");
                    if (r.extraEffects != null)
                        for (int j = 0; j < r.extraEffects.Count; j++) CheckEntry(r.extraEffects[j], $"Rule #{i + 1} extra #{j + 1}", issues);
                }
            }
            return issues;
        }

        private static void CheckEntry(EffectEntry e, string label, List<string> issues)
        {
            if (e == null) { issues.Add($"{label} is empty"); return; }
            if (e.effect == null) { issues.Add($"{label}: no effect type picked"); return; }
            if (e.target == null) issues.Add($"{label}: no target");

            var type = e.effect.GetType();
            var hidden = (HideInSubclassMenuAttribute)Attribute.GetCustomAttribute(type, typeof(HideInSubclassMenuAttribute), false);
            if (hidden != null) issues.Add($"{label}: uses shelved effect '{EffectName(e.effect)}'");

            if (NeedsPositiveValue.Contains(type) && e.value <= 0) issues.Add($"{label}: {EffectName(e.effect)} value is {e.value}");
            if (e.effect is ApplyStatusEffect s)
            {
                if (s.status == null) issues.Add($"{label}: no status asset");
                else if (ShelvedMechanics.IsShelved(s.status.effectType)) issues.Add($"{label}: uses shelved status '{s.status.displayName}'");
            }
        }

        // ── Create / duplicate ──────────────────────────────────────────

        public static string FolderFor(CharacterID owner) => owner == CharacterID.Enemy ? EnemyFolder : PlayerFolder;

        public static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            string parent = System.IO.Path.GetDirectoryName(folder).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(folder));
        }

        public static CardDataBlueprint CreateCard(CharacterID owner, IEnumerable<CardDataBlueprint> existing)
        {
            string folder = FolderFor(owner);
            EnsureFolder(folder);

            var card = ScriptableObject.CreateInstance<CardDataBlueprint>();
            card.cardId = NextId(existing, owner).ToString();
            card.cardName = "New Card";
            card.energyCost = 1;
            card.actionBlueprint = new ActionNodeData
            {
                sourceId = owner,
                isExclusive = true,
                effects = new List<EffectEntry> { new EffectEntry(new DamageEffect(), new OpponentTarget(), 5) },
                rules = new List<ConditionalRule>()
            };

            string path = AssetDatabase.GenerateUniqueAssetPath($"{folder}/New Card.asset");
            AssetDatabase.CreateAsset(card, path);
            AssetDatabase.SaveAssets();
            return card;
        }

        public static CardDataBlueprint DuplicateCard(CardDataBlueprint source, IEnumerable<CardDataBlueprint> existing)
        {
            string srcPath = AssetDatabase.GetAssetPath(source);
            string folder = System.IO.Path.GetDirectoryName(srcPath).Replace('\\', '/');
            string dst = AssetDatabase.GenerateUniqueAssetPath($"{folder}/{SafeFileName(source.cardName)} Copy.asset");
            if (!AssetDatabase.CopyAsset(srcPath, dst)) return null;

            var copy = AssetDatabase.LoadAssetAtPath<CardDataBlueprint>(dst);
            copy.cardId = NextId(existing, OwnerOf(source)).ToString();
            copy.cardName = source.cardName + " Copy";
            EditorUtility.SetDirty(copy);
            AssetDatabase.SaveAssets();
            return copy;
        }

        /// <summary>Renames the asset file to match cardName. Returns an error message or null.</summary>
        public static string SyncFileName(CardDataBlueprint card)
        {
            if (card == null || string.IsNullOrWhiteSpace(card.cardName)) return "Card has no name";
            string path = AssetDatabase.GetAssetPath(card);
            string wanted = SafeFileName(card.cardName);
            if (System.IO.Path.GetFileNameWithoutExtension(path) == wanted) return null;
            string err = AssetDatabase.RenameAsset(path, wanted);
            return string.IsNullOrEmpty(err) ? null : err;
        }

        public static string SafeFileName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "Card";
            foreach (char c in System.IO.Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
            return name.Trim();
        }
    }
}
