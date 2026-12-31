using UnityEngine;
[CreateAssetMenu(menuName="Surfaces/Surface Profile", fileName="Surface Profile")]
public class SurfaceProfile : ScriptableObject
{
    public Color tint = new Color(.18f, .55f, .76f, 1f);
    [Range(0,1)] public float smoothness = .42f;
    public Texture2D albedo;
    [ContextMenu("Polish")] void Polish() { smoothness = .95f; }
}
