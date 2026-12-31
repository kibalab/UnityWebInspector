---
order: 3
description: Switch the Standard shader to Cutout and adjust Alpha Cutoff in a live material inspector.
---

# Standard material

## Rendering Mode {#example}

Change **Rendering Mode** from **Opaque** to **Cutout**. **Alpha Cutoff** appears under **Main Maps**. Drag the slider, then switch back to **Opaque** to hide it.

## Export your material {#export}

This example uses Unity 2022.3’s built-in Standard shader. The available controls depend on the shader’s `ShaderGUI`.

Select a Material in the Project window and choose **Tools → Web Inspector → Export Web Inspector (Portable)**. [Serve the exported folder](./export.md#publish) to try your own settings. The page shows the Inspector controls without running the scene.
