using System;
using System.Linq;
using ProjectTimeline.Timeline;
using UnityEditor;
using UnityEngine;

namespace ProjectTimeline.EditorTools
{
    /// <summary>
    /// Draws a type-picker dropdown next to a [SerializeReference, SubclassSelector] field,
    /// then the selected instance's fields underneath.
    /// </summary>
    [CustomPropertyDrawer(typeof(SubclassSelectorAttribute))]
    public class SubclassSelectorDrawer : PropertyDrawer
    {
        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            return EditorGUI.GetPropertyHeight(property, label, true);
        }

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            if (property.propertyType != SerializedPropertyType.ManagedReference)
            {
                EditorGUI.PropertyField(position, property, label, true);
                return;
            }

            EditorGUI.BeginProperty(position, label, property);

            float labelWidth = EditorGUIUtility.labelWidth;
            var buttonRect = new Rect(position.x + labelWidth + 2f, position.y,
                                      position.width - labelWidth - 2f, EditorGUIUtility.singleLineHeight);

            object current = property.managedReferenceValue;
            string currentName = current == null ? "(None)" : ObjectNames.NicifyVariableName(current.GetType().Name);

            if (EditorGUI.DropdownButton(buttonRect, new GUIContent(currentName), FocusType.Keyboard))
            {
                ShowTypeMenu(property, current?.GetType());
            }

            EditorGUI.PropertyField(position, property, label, true);
            EditorGUI.EndProperty();
        }

        private void ShowTypeMenu(SerializedProperty property, Type currentType)
        {
            var serializedObject = property.serializedObject;
            string path = property.propertyPath;
            Type baseType = GetBaseType();

            var menu = new GenericMenu();
            menu.AddItem(new GUIContent("(None)"), currentType == null, () => Assign(serializedObject, path, null));

            var types = TypeCache.GetTypesDerivedFrom(baseType)
                .Where(t => !t.IsAbstract && !t.IsGenericType
                            && !t.IsDefined(typeof(HideInSubclassMenuAttribute), false)
                            && !typeof(UnityEngine.Object).IsAssignableFrom(t)
                            && t.GetConstructor(Type.EmptyTypes) != null)
                .OrderBy(t => t.Name);

            foreach (var type in types)
            {
                var captured = type;
                menu.AddItem(new GUIContent(ObjectNames.NicifyVariableName(type.Name)), type == currentType,
                    () => Assign(serializedObject, path, Activator.CreateInstance(captured)));
            }
            menu.ShowAsContext();
        }

        private Type GetBaseType()
        {
            Type t = fieldInfo.FieldType;
            if (t.IsArray) return t.GetElementType();
            if (t.IsGenericType && t.GetGenericArguments().Length == 1) return t.GetGenericArguments()[0];
            return t;
        }

        private static void Assign(SerializedObject serializedObject, string path, object value)
        {
            serializedObject.Update();
            var prop = serializedObject.FindProperty(path);
            prop.managedReferenceValue = value;
            prop.isExpanded = true;
            serializedObject.ApplyModifiedProperties();
        }
    }
}
