using UnityEngine;

public sealed class PulseScope : MonoBehaviour
{
    public int shape;
    public int cycles = 3;
    public float amplitude = 0.78f;
    public Color trace = new Color(0.19f, 0.92f, 0.83f);
    public bool echo = true;
    public float delay = 0.18f;

    public float Sample(float phase)
    {
        float t = Mathf.Repeat(phase, 1f);
        if (shape == 1) return 1f - 4f * Mathf.Abs(t - 0.5f);
        if (shape == 2) return t < 0.5f ? 1f : -1f;
        return Mathf.Sin(2f * Mathf.PI * t);
    }
}
