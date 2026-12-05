using System.Collections.Generic;
using NUnit.Framework;
using ProjectTimeline.Timeline;
using UnityEditor;

namespace ProjectTimeline.Tests
{
    /// <summary>Every card asset in the project must be loadable and fully configured.</summary>
    public class CardAssetIntegrityTests
    {
        private static IEnumerable<string> CardPaths()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:CardDataBlueprint"))
                yield return AssetDatabase.GUIDToAssetPath(guid);
        }

        [TestCaseSource(nameof(CardPaths))]
        public void Card_IsFullyConfigured(string path)
        {
            var card = AssetDatabase.LoadAssetAtPath<CardDataBlueprint>(path);
            Assert.IsNotNull(card, "asset loads");
            Assert.IsNotNull(card.actionBlueprint, "has action");
            Assert.IsNotEmpty(card.actionBlueprint.effects, "has at least one effect");

            foreach (var entry in card.actionBlueprint.effects)
            {
                Assert.IsNotNull(entry?.effect, "every entry has an effect type picked");
                Assert.IsNotNull(entry.target, "every entry has a target rule");
            }

            foreach (var rule in card.actionBlueprint.rules)
            {
                Assert.IsNotNull(rule?.condition, "every rule has a condition");
                foreach (var extra in rule.extraEffects)
                {
                    Assert.IsNotNull(extra?.effect, "every extra entry has an effect type picked");
                    Assert.IsNotNull(extra.target, "every extra entry has a target rule");
                }
            }
        }
    }
}
