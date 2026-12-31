using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Kiba.WebInspector.Portable
{
    internal static class MaterialThumbnail
    {
        // Never instantiate a custom ShaderGUI or run its ValidateMaterial.
        sealed class PreviewOnly : MaterialEditor
        {
            public override void OnEnable() {}
            public override void OnDisable() {}
        }

        const BindingFlags Methods = BindingFlags.Instance | BindingFlags.NonPublic;
        static readonly MethodInfo Init = typeof(MaterialEditor).GetMethod("Init", Methods, null, Type.EmptyTypes, null);
        static readonly MethodInfo Draw = typeof(MaterialEditor).GetMethod("DoRenderPreview", Methods, null,
            new[] {typeof(PreviewRenderUtility), typeof(bool)}, null);

        // Only referenced 2D material maps receive a small, shared slot icon.
        // A render target can contain unrelated frame data and is never read.
        internal static string MapIcon(Texture2D source)
        {
            if (!source || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return null;
            var previous = RenderTexture.active;
            RenderTexture buffer = null;
            Texture2D thumbnail = null;
            try
            {
                const int size = 64;
                buffer = RenderTexture.GetTemporary(size, size, 0, RenderTextureFormat.ARGB32);
                Graphics.Blit(source, buffer);
                RenderTexture.active = buffer;
                thumbnail = new Texture2D(size, size, TextureFormat.RGBA32, false);
                thumbnail.ReadPixels(new Rect(0, 0, size, size), 0, 0);
                return "data:image/png;base64," + Convert.ToBase64String(thumbnail.EncodeToPNG());
            }
            catch (Exception) { return null; }
            finally
            {
                RenderTexture.active = previous;
                if (buffer) RenderTexture.ReleaseTemporary(buffer);
                if (thumbnail) Object.DestroyImmediate(thumbnail);
            }
        }

        internal static string Read(Material m)
        {
            if (!m || !m.shader || !m.shader.isSupported || Init == null || Draw == null ||
                SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return null;
            Material copy = null;
            var rect = new Rect(0, 0, 32, 32);
            Editor editor = null;
            Texture2D icon = null;
            PreviewRenderUtility preview = null;
            var previous = RenderTexture.active;
            try
            {
                // Rendering a source asset directly can invoke its validation hook.
                copy = new Material(m) { hideFlags = HideFlags.HideAndDontSave };
                editor = Editor.CreateEditor(copy, typeof(PreviewOnly));
                Init.Invoke(editor, null);
                preview = new PreviewRenderUtility();
                // Render only the preview mesh into a dedicated transparent target.
                preview.BeginPreview(EditorGUIUtility.PixelsToPoints(rect), GUIStyle.none);
                preview.camera.backgroundColor = Color.clear;
                preview.camera.clearFlags = CameraClearFlags.SolidColor;
                Texture texture;
                try { Draw.Invoke(editor, new object[] { preview, true }); }
                finally { texture = preview.EndPreview(); }
                if (!(texture is RenderTexture target) || target.width != 32 || target.height != 32) return null;
                RenderTexture.active = target;
                icon = new Texture2D(32, 32, TextureFormat.RGBA32, false);
                icon.ReadPixels(rect, 0, 0);
                return "data:image/png;base64," + Convert.ToBase64String(icon.EncodeToPNG());
            }
            catch (Exception)
            {
                // Internal editor APIs vary by Unity version. Keep the browser fallback available.
                return null;
            }
            finally
            {
                RenderTexture.active = previous;
                preview?.Cleanup();
                if (icon) Object.DestroyImmediate(icon);
                if (editor) Object.DestroyImmediate(editor);
                if (copy) Object.DestroyImmediate(copy);
            }
        }
    }
}
