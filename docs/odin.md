---
order: 4
description: Try grouped meters, tabs, conditional fields and buttons defined with Odin Inspector attributes.
---

# Odin Inspector

## Drone Loadout {#example}

Enable **Afterburner** and set **Multiplier** to 3. Click **Test thrust** to drain energy and generate heat. **Recharge** restores the gauges. In **Lights**, switch off **Running lights** to disable the color and intensity controls.

## What the attributes control {#code}

`BoxGroup` groups the three `ProgressBar` fields. `TabGroup` separates **Flight** from **Lights**, and `ShowIf` reveals **Multiplier** when the afterburner is on. Each button calls a C# method on the drone.

:::snippet @sample/DroneLoadout.cs lines=6-22

This example uses attributes from Odin Inspector 3.3.1.12. The browser reads the supported settings and executes the sample’s exported methods. It does not load the Odin editor or support every custom drawer.

Support for these attributes was added after 0.6.1. [View the sample on main](https://github.com/kibalab/UnityWebInspector/tree/main/site/samples).
