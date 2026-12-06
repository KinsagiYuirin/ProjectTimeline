using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using ProjectTimeline.Timeline;
using ProjectTimeline.VisualEffects;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using VContainer.Unity;

namespace ProjectTimeline.Tests
{
    /// <summary>
    /// Opens the battle scene, builds its GameLifetimeScope and checks every dependency is injected.
    /// Catches missing registrations, circular dependencies and lost scene references.
    /// </summary>
    public class SceneWiringTests
    {
        private const string ScenePath = "Assets/Scenes/CardBattleScene.unity";
        private Scene scene;
        private GameLifetimeScope scope;
        private readonly List<GameObject> spawned = new List<GameObject>();

        [SetUp]
        public void OpenScene()
        {
            if (SceneManager.GetSceneByPath(ScenePath).isLoaded)
                Assert.Ignore("Battle scene is open in the editor; close it to run the wiring test.");

            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            scope = FindInScene<GameLifetimeScope>();
        }

        [TearDown]
        public void CloseScene()
        {
            scope?.DisposeCore();
            foreach (var go in spawned) if (go != null) Object.DestroyImmediate(go);
            spawned.Clear();
            if (scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true);
        }

        private T FindInScene<T>() where T : Component
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                var c = root.GetComponentInChildren<T>(true);
                if (c != null) return c;
            }
            return null;
        }

        private List<T> FindAllInScene<T>() where T : Component
        {
            var list = new List<T>();
            foreach (var root in scene.GetRootGameObjects()) list.AddRange(root.GetComponentsInChildren<T>(true));
            return list;
        }

        private static object Get(object target, string field)
        {
            var f = target.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance);
            Assert.IsNotNull(f, $"{target.GetType().Name}.{field} exists");
            return f.GetValue(target);
        }

        private void Build()
        {
            var before = new HashSet<GameObject>(Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None));
            scope.Build();
            foreach (var go in Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (!before.Contains(go)) spawned.Add(go);
        }

        [Test]
        public void Scene_HasExactlyOneLifetimeScope()
        {
            Assert.IsNotNull(scope);
            Assert.AreEqual(1, FindAllInScene<LifetimeScope>().Count);
        }

        [Test]
        public void Container_Builds_AndInjectsEverything()
        {
            Assert.DoesNotThrow(Build);

            var turn = FindInScene<TurnManager>();
            foreach (var f in new[] { "bridge", "cards", "enemyAI", "commitService", "turnState" })
                Assert.IsNotNull(Get(turn, f), $"TurnManager.{f}");

            var ai = FindInScene<EnemyAIController>();
            Assert.IsNotNull(Get(ai, "timelineBridge"));
            Assert.IsNotNull(Get(ai, "turnState"));
            Assert.AreSame(Get(turn, "turnState"), Get(ai, "turnState"), "TurnState is a shared singleton");

            var cards = FindInScene<GameplayCardViewManager>();
            Assert.IsNotNull(Get(cards, "timelineBridge"));
            Assert.IsNotNull(Get(cards, "resolver"));

            var bridge = FindInScene<TimelineInspectorBridge>();
            Assert.IsInstanceOf<CameraShakeManager>(Get(bridge, "cameraShake"));
            Assert.IsInstanceOf<FloatingTextManager>(Get(bridge, "floatingText"));

            foreach (var slot in FindAllInScene<TimelineSlotUI>()) Assert.IsNotNull(Get(slot, "viewManager"), slot.name);
            foreach (var vis in FindAllInScene<TimelineSlotVisualizer>()) Assert.IsNotNull(Get(vis, "resolver"), vis.name);

            var phaseLabel = FindInScene<BossPhaseLabel>();
            Assert.IsNotNull(phaseLabel, "enemy HUD has a boss phase label");
            Assert.IsNotNull(Get(phaseLabel, "enemyAI"));
        }

        [Test]
        public void Bridge_SceneReferencesSurvivedTheSplit()
        {
            var bridge = FindInScene<TimelineInspectorBridge>();

            var hud = (CharacterHudView)Get(bridge, "hud");
            Assert.IsNotNull(hud.playerHpText); Assert.IsNotNull(hud.enemyHpText);
            Assert.IsNotNull(hud.playerHpFill); Assert.IsNotNull(hud.enemyShieldFill);
            Assert.IsNotNull(hud.statusIconPrefab); Assert.IsNotNull(hud.playerStatusContainer);

            var feedback = (CombatFeedbackView)Get(bridge, "feedback");
            Assert.IsNotNull(feedback.playerSpriteRenderer); Assert.IsNotNull(feedback.enemySpriteRenderer);
            Assert.AreEqual(0.3f, feedback.flashDuration, 1e-4f);

            var slots = (TimelineSlotVisualizerSet)Get(bridge, "slots");
            Assert.AreEqual(TimelineModel.TIMELINE_SLOTS, slots.playerSlotVisualizers.Count);
            Assert.AreEqual(TimelineModel.TIMELINE_SLOTS, slots.enemySlotVisualizers.Count);
            for (int i = 0; i < TimelineModel.TIMELINE_SLOTS; i++)
            {
                Assert.AreEqual(i, slots.playerSlotVisualizers[i].slotIndex);
                Assert.AreEqual(i, slots.enemySlotVisualizers[i].slotIndex);
                StringAssert.Contains("Player", slots.playerSlotVisualizers[i].transform.parent.parent.name);
                StringAssert.Contains("Enemy", slots.enemySlotVisualizers[i].transform.parent.parent.name);
            }

            Assert.IsNotNull(Get(bridge, "playheadSlider"));
        }

        [Test]
        public void StartingDeck_HasNoMissingCards()
        {
            var cards = FindInScene<GameplayCardViewManager>();
            Assert.IsNotEmpty(cards.startingDeck);
            foreach (var c in cards.startingDeck) Assert.IsTrue(c != null, "deck entry is missing");
        }
    }
}
