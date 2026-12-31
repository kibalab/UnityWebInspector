using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(SpeedLimiter))]
public sealed class SpeedLimiterEditor : Editor
{
    public override void OnInspectorGUI()
    {
        var component = (SpeedLimiter)target;
        component.enableSpeed = EditorGUILayout.Toggle("Enable Speed", component.enableSpeed);

        if (component.enableSpeed)
        {
            component.speed = EditorGUILayout.FloatField("Speed", component.speed);
            component.speed = Mathf.Clamp(component.speed, 0f, 100f);
        }
    }
}
