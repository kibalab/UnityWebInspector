using System;
using System.Collections.Generic;
using UnityEngine;

public class InspectorProject : MonoBehaviour
{
    public SurfaceProfile profile;
    public Material surface;
    public Texture2D pattern;
    public Transform anchor;
    public List<SurfaceProfile> layers = new List<SurfaceProfile>();
    public List<Band> bands = new List<Band>();
    [SerializeReference] public Filter filter;
    [SerializeReference] public List<Filter> filters = new List<Filter>();
    [ContextMenuItem("Set Middle",nameof(Middle))]
    public float intensity = .35f;
    void Middle() { intensity = .5f; }
    [ContextMenu("Surface/Boost")]
    void Boost() { intensity = 2f; }
    [ContextMenu("Surface/Boost", true)]
    bool CanBoost() { return intensity < 1f; }
    void OnValidate() { intensity = Mathf.Clamp01(intensity); }

    [Serializable] public class Band {
        public string label = "Band";
        public float width = .35f;
        public SurfaceProfile target;
    }
    [Serializable] public abstract class Filter { public bool enabled = true; }
    [Serializable] public class Blur : Filter { [Range(0, 10)] public int samples = 3; }
    [Serializable] public class Tint : Filter { public Color tint = new Color(.18f, .55f, .76f, 1f); }
}
