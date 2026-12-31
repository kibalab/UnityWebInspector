---
order: 1
description: Try a Unity custom inspector in your browser and see the C# that controls it.
---

# UnityWebInspector

Export a GameObject, Material or ScriptableObject from Unity and let readers try its Inspector on a static site. Changes stay in the browser.

## Speed Limiter {#example}

Turn on **Enable Speed**. Enter `120` in **Speed** and press Enter. The value drops to `100`. Turn the checkbox off to hide the field.

## How the field works {#code}

The sample’s `OnInspectorGUI` decides when to draw **Speed**. The browser runs the exported instructions each time you edit a value, including the call to `Mathf.Clamp`.

:::snippet @shared/snippets/SpeedLimiterEditor.cs method=SpeedLimiterEditor.OnInspectorGUI

[Install and export](./export.md) · [Custom editor](./custom.md) · [Odin Inspector](./odin.md) · [Standard material](./material.md) · [GitHub](https://github.com/kibalab/UnityWebInspector)
