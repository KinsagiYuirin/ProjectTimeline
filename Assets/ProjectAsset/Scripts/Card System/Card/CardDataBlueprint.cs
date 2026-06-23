using UnityEngine;

namespace ProjectTimeline.Timeline
{
    /// <summary>
    /// ScriptableObject blueprint representing static card metadata.
    /// Holds energy cost, visual descriptors, and the action node payload.
    /// </summary>
    [CreateAssetMenu(fileName = "NewCardBlueprint", menuName = "Project Timeline/Card Blueprint")]
    public class CardDataBlueprint : ScriptableObject
    {
        [Header("Card Metadata")]
        public string cardId;
        public string cardName;
        
        [TextArea(2, 5)]
        public string cardDescription;

        [Header("Usage Costs")]
        public int energyCost;

        [Header("Visual Elements")]
        public Sprite icon;
        
        [Header("Retain Mechanics")]
        [Tooltip("หากติ๊กถูก การ์ดใบนี้จะไม่โดนทิ้งลงสุสานเมื่อจบเทิร์น และจะอยู่บนมือต่อในเทิร์นหน้า")]
        public bool isRetain = false;

        [Header("Action Configuration blueprint")]
        [Tooltip("Configure stats, speed, and type directly inside this node payload.")]
        public ActionNodeData actionBlueprint;

        public CardType cardType => actionBlueprint != null ? actionBlueprint.CardType : CardType.Normal;
        public CardSpeed cardSpeed => actionBlueprint != null ? actionBlueprint.cardSpeed : CardSpeed.Normal;
    }
}