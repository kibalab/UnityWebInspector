---
order: 3
description: Change the waveform in a custom Unity editor and watch the graph redraw.
---

# Custom editor

## Pulse Scope {#example}

Select **Triangle** or **Square** and drag **Cycles**. Click the **Trace** swatch to change the main curve’s color. Turn off **Echo** to hide the purple trace and the **Delay** slider.

## Drawing the waveform {#code}

`OnInspectorGUI` draws the grid with `EditorGUI.DrawRect` and connects 257 samples with `Handles.DrawAAPolyLine`. Changing **Amplitude** recalculates the points and the percentage above the graph.

:::snippet @sample/Editor/PulseScopeEditor.cs method=PulseScopeEditor.OnInspectorGUI

The drawing features in this example were added after 0.6.1. See [PulseScope and its editor on main](https://github.com/kibalab/UnityWebInspector/tree/main/site/samples).
