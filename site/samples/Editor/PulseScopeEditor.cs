using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(PulseScope))]
public sealed class PulseScopeEditor : Editor
{
    public override void OnInspectorGUI()
    {
        var pulse = (PulseScope)target;
        DrawScope(pulse);
        GUILayout.Space(4);
        pulse.shape = GUILayout.Toolbar(pulse.shape, new[] { "Sine", "Triangle", "Square" });
        pulse.cycles = EditorGUILayout.IntSlider("Cycles", pulse.cycles, 1, 8);
        pulse.amplitude = EditorGUILayout.Slider("Amplitude", pulse.amplitude, 0f, 1f);
        pulse.trace = EditorGUILayout.ColorField("Trace", pulse.trace);
        pulse.echo = EditorGUILayout.Toggle("Echo", pulse.echo);
        if (pulse.echo)
            pulse.delay = EditorGUILayout.Slider("Delay", pulse.delay, 0f, 0.5f);
    }

    static void DrawScope(PulseScope pulse)
    {
        Rect r = GUILayoutUtility.GetRect(0, 170, GUILayout.ExpandWidth(true));
        EditorGUI.DrawRect(r, new Color(0.055f, 0.084f, 0.13f));
        float left = r.x + 14, top = r.y + 38, width = r.width - 28;
        var grid = new Color(0.14f, 0.2f, 0.26f);
        for (int i = 0; i <= 16; i++)
            EditorGUI.DrawRect(new Rect(left + width * i / 16, top, 1, 116), grid);
        for (int i = 0; i <= 8; i++)
            EditorGUI.DrawRect(new Rect(left, top + 14.5f * i, width, 1), grid);
        EditorGUI.DrawRect(new Rect(left, top + 58, width, 1), new Color(0.28f, 0.38f, 0.5f));

        var title = new GUIStyle(EditorStyles.miniBoldLabel);
        title.normal.textColor = pulse.trace;
        GUI.Label(new Rect(left, r.y + 9, 130, 18), "PULSE   /   01", title);
        title.alignment = TextAnchor.MiddleRight;
        title.normal.textColor = new Color(0.87f, 0.9f, 1f);
        GUI.Label(new Rect(left, r.y + 9, width, 18),
            pulse.cycles + " CYCLES    ·    " + Mathf.RoundToInt(pulse.amplitude * 100) + "%", title);

        var previous = Handles.color;
        if (pulse.echo)
            Trace(pulse, left, top, width, pulse.delay, 0.58f, new Color(0.67f, 0.5f, 1f));
        Trace(pulse, left, top, width, 0f, 1f, pulse.trace);
        Handles.color = previous;
    }

    static void Trace(PulseScope pulse, float left, float top, float width, float delay, float gain, Color color)
    {
        var points = new Vector3[257];
        for (int i = 0; i < points.Length; i++)
        {
            float t = i / 256f;
            float y = pulse.Sample(t * pulse.cycles - delay) * pulse.amplitude * gain;
            points[i] = new Vector3(left + t * width, top + 58 - y * 54, 0);
        }
        Handles.color = new Color(color.r, color.g, color.b, 0.12f);
        Handles.DrawAAPolyLine(7, points);
        Handles.color = color;
        Handles.DrawAAPolyLine(2, points);
    }
}
