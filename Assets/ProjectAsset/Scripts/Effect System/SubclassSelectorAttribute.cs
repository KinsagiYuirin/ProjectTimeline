using System;
using UnityEngine;

namespace ProjectTimeline.Timeline
{
    /// <summary>
    /// Put on a [SerializeReference] field to get a type-picker dropdown in the Inspector
    /// listing every concrete subclass of the field type.
    /// </summary>
    public class SubclassSelectorAttribute : PropertyAttribute { }

    /// <summary>
    /// Hides a class from the SubclassSelector type menu (the code still works and existing data still loads).
    /// Used to shelve mechanics without deleting them.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public class HideInSubclassMenuAttribute : Attribute
    {
        public string reason;
        public HideInSubclassMenuAttribute(string reason = null) { this.reason = reason; }
    }
}
