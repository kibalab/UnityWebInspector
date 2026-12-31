using Sirenix.OdinInspector;
using UnityEngine;

public sealed class DroneLoadout : MonoBehaviour
{
    [BoxGroup("Telemetry"), ProgressBar(0, 100, 0.18f, 0.68f, 0.94f)]
    public int shield = 84;

    [BoxGroup("Telemetry"), ProgressBar(0, 100, 0.14f, 0.76f, 0.54f)]
    public int energy = 65;

    [BoxGroup("Telemetry"), ProgressBar(0, 100, 0.96f, 0.47f, 0.20f)]
    public int heat = 28;

    [TabGroup("Flight"), PropertyRange(1, 10)]
    public int thrust = 6;

    [TabGroup("Flight")]
    public bool afterburner;

    [TabGroup("Flight"), ShowIf(nameof(afterburner)), PropertyRange(1, 3)]
    public int multiplier = 2;

    [TabGroup("Lights"), LabelText("Running lights")]
    public bool lights = true;

    [TabGroup("Lights"), EnableIf(nameof(lights))]
    public Color tint = new Color(0.16f, 0.84f, 1f);

    [TabGroup("Lights"), EnableIf(nameof(lights)), PropertyRange(0, 1)]
    public float intensity = 0.8f;

    [Button("Test thrust")]
    void TestThrust()
    {
        int cost = thrust * (afterburner ? multiplier : 1);
        energy = Mathf.Max(0, energy - cost);
        heat = Mathf.Min(100, heat + cost);
    }

    [Button("Recharge")]
    void Recharge()
    {
        shield = energy = 100;
        heat = 0;
    }
}
