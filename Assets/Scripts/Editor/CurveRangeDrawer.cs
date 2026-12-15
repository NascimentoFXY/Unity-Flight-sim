using UnityEditor;
using UnityEngine;

/// <summary>Mostra a curva em um gráfico alto, com os limites do CurveRange.</summary>
[CustomPropertyDrawer(typeof(CurveRangeAttribute))]
public class CurveRangeDrawer : PropertyDrawer
{
    public override float GetPropertyHeight(SerializedProperty property, GUIContent label) => EditorGUIUtility.singleLineHeight * 4f;

    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        if (property.propertyType != SerializedPropertyType.AnimationCurve) EditorGUI.PropertyField(position, property, label);
        else EditorGUI.CurveField(position, property, Color.green, ((CurveRangeAttribute)attribute).range, label);
    }
}
