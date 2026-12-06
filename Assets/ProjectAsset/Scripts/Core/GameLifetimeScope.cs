using ProjectTimeline.VisualEffects;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace ProjectTimeline.Timeline
{
    /// <summary>
    /// Composition root of the battle scene. Registers the scene managers and services,
    /// then injects scene components that are not registered themselves (slot UIs / visualizers).
    /// Runtime-spawned prefabs (cards, timeline icons) are injected through IObjectResolver.Instantiate.
    /// </summary>
    [DefaultExecutionOrder(-5000)]
    public class GameLifetimeScope : LifetimeScope
    {
        [Header("Optional scene services (auto-created when empty)")]
        [SerializeField] private CameraShakeManager cameraShake;
        [SerializeField] private FloatingTextManager floatingText;

        protected override void Configure(IContainerBuilder builder)
        {
            // Plain C# state & services
            builder.Register<TurnState>(Lifetime.Singleton);
            builder.Register<TurnCommitService>(Lifetime.Singleton);

            // Scene managers (resolved + injected when the container is built, before their Awake)
            builder.RegisterComponentInHierarchy<TimelineInspectorBridge>();
            builder.RegisterComponentInHierarchy<GameplayCardViewManager>();
            builder.RegisterComponentInHierarchy<EnemyAIController>();
            builder.RegisterComponentInHierarchy<TurnManager>();

            // Visual services
            if (cameraShake != null) builder.RegisterComponent(cameraShake);
            else builder.RegisterComponentOnNewGameObject<CameraShakeManager>(Lifetime.Singleton, "CameraShakeManager");

            if (floatingText != null) builder.RegisterComponent(floatingText);
            else builder.RegisterComponentOnNewGameObject<FloatingTextManager>(Lifetime.Singleton, "FloatingTextManager");

            builder.RegisterBuildCallback(InjectSceneComponents);
        }

        private void InjectSceneComponents(IObjectResolver resolver)
        {
            foreach (var root in gameObject.scene.GetRootGameObjects())
            {
                foreach (var slot in root.GetComponentsInChildren<TimelineSlotUI>(true)) resolver.Inject(slot);
                foreach (var vis in root.GetComponentsInChildren<TimelineSlotVisualizer>(true)) resolver.Inject(vis);
                foreach (var label in root.GetComponentsInChildren<BossPhaseLabel>(true)) resolver.Inject(label);
            }
        }
    }
}
