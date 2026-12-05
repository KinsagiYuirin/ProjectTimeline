using UnityEngine;

namespace ProjectTimeline.Timeline
{
    /// <summary>
    /// Put on a [SerializeReference] field to get a type-picker dropdown in the Inspector
    /// listing every concrete subclass of the field type.
    /// </summary>
    public class SubclassSelectorAttribute : PropertyAttribute { }
}
