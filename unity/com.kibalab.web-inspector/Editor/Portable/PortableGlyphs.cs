// Optional static ASCII glyph atlas for Unity's bundled Inter face.
// Uses TextCore glyphs, never a rendered inspector, screenshot, or active render target.
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore;
using UnityEngine.TextCore.LowLevel;

namespace Kiba.WebInspector.Portable
{
    internal static class PortableGlyphs
    {
        [Serializable]
        public sealed class Atlas
        {
            public string face, style, mode, src;
            public int size, width, height;
            public float ascent, descent, lineHeight;
            // Seven values per printable ASCII code point starting at U+0020.
            // x, y (top-left atlas coordinates), width, height, bearingX, bearingY, advance.
            public float[] glyphs;
        }

        static readonly MethodInfo Render = typeof(FontEngine).GetMethod(
            "RenderGlyphToTexture", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static,
            null, new []{ typeof(Glyph), typeof(int), typeof(GlyphRenderMode), typeof(Texture2D) }, null);

        public static Atlas Build(string face, int size, bool hinted = true, bool autoHint = false)
        {
            if (face != "Regular" && face != "SemiBold" && face != "Small") throw new ArgumentException(nameof(face));
            if (size < 6 || size > 32) throw new ArgumentOutOfRangeException(nameof(size));
            string dir = Path.Combine(EditorApplication.applicationContentsPath,"Resources","Fonts");
            string stem = Path.Combine(dir, "Inter-" + face);
            string path = stem + (File.Exists(stem + ".ttf") ? ".ttf" : ".otf");
            if (Render == null || !File.Exists(path) || !File.Exists(Path.Combine(dir,"Inter-LICENSE.txt"))) return null;
            if ((int)FontEngine.LoadFontFace(path,size) != 0) return null;
            FaceInfo info = FontEngine.GetFaceInfo();
            int cell = size * 2 + 4;
            int w = cell * 16, h = cell * 6;
            var flags = GlyphLoadFlags.LOAD_RENDER;
            if (!hinted) flags |= GlyphLoadFlags.LOAD_NO_HINTING;
            if (autoHint) flags |= GlyphLoadFlags.LOAD_FORCE_AUTOHINT;
            var mode = hinted ? GlyphRenderMode.SMOOTH_HINTED : GlyphRenderMode.SMOOTH;
            var atlas = new Atlas { face = face, style = info.styleName, mode = mode.ToString() + (autoHint?"_AUTO":""),
                size = size, ascent = info.ascentLine, descent = info.descentLine, lineHeight = info.lineHeight,
                width = w, height = h, glyphs = new float[95 * 7] };
            Texture2D mask = null, rgba = null;
            try
            {
                mask = new Texture2D(w, h, TextureFormat.Alpha8, false, true);
                mask.LoadRawTextureData(new byte[w*h]);
                mask.Apply(false,false);
                for(int i=0; i<95; i++)
                {
                    Glyph g;
                    if (!FontEngine.TryGetGlyphWithUnicodeValue((uint)(32+i),flags,out g)) return null;
                    int x = (i%16)*cell + 1, y = (i/16)*cell + 1;
                    var box = g.glyphRect;
                    var m = g.metrics;
                    if(box.width > cell - 2 || box.height > cell - 2) return null;
                    int k = i*7;
                    atlas.glyphs[k] = x;
                    atlas.glyphs[k+1] = y;
                    atlas.glyphs[k+2] = box.width;
                    atlas.glyphs[k+3] = box.height;
                    atlas.glyphs[k+4] = m.horizontalBearingX;
                    atlas.glyphs[k+5] = m.horizontalBearingY;
                    atlas.glyphs[k+6] = m.horizontalAdvance;
                    if (box.width == 0 || box.height == 0) continue;
                    g.glyphRect = new GlyphRect(x,h-y-box.height,box.width,box.height);
                    var error = (FontEngineError)Render.Invoke(null,new object[] {g,0,mode,mask});
                    if ((int)error!=0) return null;
                }
                byte[] raw = mask.GetRawTextureData();
                var pixels = new Color32[w*h];
                for(int i=0;i<pixels.Length;i++)pixels[i] = new Color32(255,255,255,raw[i]);
                rgba = new Texture2D(w,h,TextureFormat.RGBA32,false,true);
                rgba.SetPixels32(pixels);
                rgba.Apply(false,false);
                atlas.src = "data:image/png;base64," + Convert.ToBase64String(ImageConversion.EncodeToPNG(rgba));
                return atlas;
            }
            finally
            {
                if(mask)UnityEngine.Object.DestroyImmediate(mask);
                if(rgba)UnityEngine.Object.DestroyImmediate(rgba);
            }
        }
    }
}
