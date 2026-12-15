using UnityEngine;

/// <summary>Fixa os limites do editor de uma curva no Inspector. Ver CurveRangeDrawer.</summary>
public class CurveRangeAttribute : PropertyAttribute
{
    public readonly Rect range;
    public CurveRangeAttribute(float minX, float minY, float maxX, float maxY) => range = Rect.MinMaxRect(minX, minY, maxX, maxY);
}
