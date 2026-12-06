using NUnit.Framework;
using ProjectTimeline.Timeline;
using UnityEditor;

namespace ProjectTimeline.Tests
{
    /// <summary>Every enemy AI profile in the project is free of common setup mistakes.</summary>
    public class EnemyProfileAssetTests
    {
        [Test]
        public void AllProfiles_HaveNoRuleIssues_AndOrderedPhases()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:EnemyAIProfileSO"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var profile = AssetDatabase.LoadAssetAtPath<EnemyAIProfileSO>(path);
                CollectionAssert.IsEmpty(profile.FindRuleIssues(), path);
                for (int i = 1; i < profile.phases.Count; i++)
                    Assert.LessOrEqual(profile.phases[i].enterAtHpRatio, profile.phases[i - 1].enterAtHpRatio, path);
            }
        }
    }
}
