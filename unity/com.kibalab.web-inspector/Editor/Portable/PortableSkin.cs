using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Kiba.WebInspector.Portable
{
    // Only editor-owned resources are read. Neither the active render target nor
    // the contents of any selected object's texture are used as icon sources.
    sealed class PortableSkin
    {
        const BindingFlags Static = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
        static readonly MethodInfo LoadIcon = typeof(EditorGUIUtility).GetMethod("LoadIconForSkin", Static,
            null, new[] {typeof(string), typeof(int)}, null);
        static readonly MethodInfo LoadSkin = typeof(GUIUtility).GetMethod("GetBuiltinSkin", Static,
            null, new[] {typeof(int)}, null);
        static readonly Type ResourcesType = typeof(Editor).Assembly.GetType("UnityEditor.Experimental.EditorResources");
        static readonly string[] States = { "normal","hover","active","focused","onNormal","onHover","onActive","onFocused" };
        static readonly string[] StyleNames = {
            "label","ControlLabel","BoldLabel","MiniLabel","MiniBoldLabel","WordWrappedLabel","WordWrappedMiniLabel",
            "textfield","textarea","MiniTextField","toggle","ToggleMixed","button","minibutton","minibuttonleft",
            "minibuttonmid","minibuttonright","Popup","MiniPopup","Toolbar","toolbarbutton","toolbarbuttonLeft",
            "toolbarbuttonRight","ToolbarPopup","ToolbarDropDown","ToolbarSearchTextField","ObjectField",
            "ObjectFieldButton","ObjectFieldMiniThumb","ObjectFieldThumb","IN ObjectField","Foldout","FoldoutHeader",
            "FoldoutHeaderIcon","HelpBox","IN Title","IN Title Flat","IN TitleText","IN Foldout","Titlebar Foldout",
            "IN LockButton","IN BigTitle","IN BigTitle Inner","ColorField","ColorPickerBox","IN DropDown","IN Footer","HeaderButton","InspectorDefaultMargins",
            "horizontalSlider","horizontalSliderThumb","verticalScrollbar","verticalScrollbarThumb","box","RL Header",
            "ColorPickerOriginalColor","ColorPickerCurrentColor","ColorPicker2DThumb","ColorPickerHueRing",
            "ColorPickerHueRing HDR","ColorPickerHueRingThumb","ColorPickerSliderBackground","ColorPickerHorizThumb","ColorPickerBackground",
            "ColorPickerExposureSwatch","ColorPickerCurrentExposureSwatchBorder","EyeDropper.Large",
            "MenuItem","MenuItemMixed","MenuItemCheck","MenuBackground","MenuItemBackground","GenericMenu",
            "RL Background","RL Footer","RL FooterButton","RL Element","RL DragHandle","IconButton","DropDownButton"
        };
        static readonly string[] IconNames = {
            "_Help","_Popup","_Menu","Preset.Context","LockIcon","LockIcon-On","pick","icon dropdown","Checkmark",
            "ColorPicker-OriginalColor","ColorPicker-CurrentColor","ColorPicker-HueRing-Thumb-Fill",
            "EyeDropper.Large","SettingsIcon","winbtn_win_close_h","winbtn_win_close_a",
            "Toolbar Plus","Toolbar Minus","Toolbar Plus More","console.infoicon","console.warnicon","console.erroricon",
            "console.infoicon.sml","console.warnicon.sml","console.erroricon.sml","IN Foldout","IN foldout on",
            "Foldout","Foldout On","IN LockButton","Settings","Search Icon","Refresh","tab_next","tab_prev",
            "GameObject Icon","Transform Icon","Prefab Icon","PrefabModel Icon","PrefabVariant Icon","cs Script Icon",
            "UnityEditor.InspectorWindow","ScriptableObject Icon","Material Icon","Mesh Icon","Texture Icon",
            "Texture2D Icon","RenderTexture Icon","Shader Icon","SceneAsset Icon","DefaultAsset Icon","PrefabOverlay",
            "SceneViewOrtho","GameObject On Icon","GameObject/On","GameObject/Off","animationdopesheetkeyframe",
            "InspectorWindow","d_UnityEditor.InspectorWindow","GameObject","Linked","Unlinked","ScaleConstraint Icon",
            "Rigidbody Icon","MeshFilter Icon","MeshRenderer Icon","BoxCollider Icon","Animator Icon","EditCollider",
            "FilterByType","VisibilityOn","VisibilityOff","winbtn_win_close","TreeEditor.Trash","P4_DeletedLocal",
            "Folder Icon","FolderEmpty Icon","FolderOpened Icon","Project","ProjectBrowser","UnityEditor.ProjectBrowser",
            "Favorite","Favorite Icon","Favorite On Icon","Favorite Off Icon","Search On Icon","FilterByLabel",
            "SearchJump","TextAsset Icon","AudioClip Icon","AnimationClip Icon","Font Icon","Add-Available",
            "TreeEditor.Duplicate","ObjectSelector","SearchFilterByType","SearchFilterByLabel","UnityLogo","UnityLogoLarge"
        };
        readonly JObject textures = new JObject();
        readonly JObject sizes = new JObject();
        readonly Dictionary<int, string> textureIds = new Dictionary<int, string>();
        readonly Dictionary<string, string> encoded = new Dictionary<string, string>();
        readonly Dictionary<string, Texture2D> used = new Dictionary<string, Texture2D>(StringComparer.Ordinal);
        readonly bool dark = EditorGUIUtility.isProSkin;
        string family;
        int unavailable;

        public JObject Read(JArray objects, ILGraph.Data il)
        {
            family = ResourcesType?.GetProperty("currentFontName", Static)?.GetValue(null) as string;
            foreach (var entity in objects.OfType<JObject>())
            {
                var target = EditorUtility.InstanceIDToObject((int)entity["id"]);
                if (target) entity["icon"] = EntityIcon(target);
            }
            foreach (string key in NamedIcons(il))
                if (!used.ContainsKey(key)) used[key] = null;

            var skin = ReadTheme(dark);
            skin["other"] = ReadTheme(!dark);
            skin["textures"] = textures;
            skin["sizes"] = sizes;
            skin["dpi"] = EditorGUIUtility.pixelsPerPoint;
            // Read only the display preferences, never private swatch libraries.
            skin["colorPicker"] = new JObject {
                ["mode"] = EditorPrefs.GetInt("CPSliderMode", 0),
                ["hdrMode"] = EditorPrefs.GetInt("CPSliderModeHDR", 0),
                ["presets"] = EditorPrefs.GetInt("CPPresetsShow", 1) != 0,
#if UNITY_6000_0_OR_NEWER
                ["defaults"] = EditorPrefs.GetInt("CPDefaultsShow", 1) != 0,
                ["colors"] = PickerPalette(),
#endif
            };
            if (unavailable > 0) skin["unavailable"] = unavailable;
            EmbedFonts(skin);
            return skin;
        }

#if UNITY_6000_0_OR_NEWER
        // Unity 6 Default picker grid order. Resolve the named values in the
        // installed engine without creating a ColorPicker window or opening a library.
        static JArray PickerPalette()
        {
            const string names =
                "red green blue yellow cyan magenta gray1 gray2 gray3 gray4 gray5 gray6 gray7 gray8 " +
                "gray9 white whiteSmoke gainsboro lightGray silver darkGray dimGray black darkRed brown firebrick crimson softRed " +
                "indianRed violetRed mediumVioletRed deepPink hotPink lightPink pink paleVioletRed maroon rosyBrown lightCoral salmon tomato darkSalmon " +
                "coral orangeRed lightSalmon sienna saddleBrown chocolate sandyBrown peru darkOrange burlywood tan moccasin peachPuff bisque " +
                "navajoWhite wheat orange darkGoldenRod goldenRod lightGoldenRod gold softYellow lightGoldenRodYellow beige lemonChiffon lightYellow yellowNice khaki " +
                "paleGoldenRod darkKhaki olive oliveDrab yellowGreen darkOliveGreen softGreen greenYellow chartreuse lawnGreen darkGreen forestGreen limeGreen darkSeaGreen " +
                "lightGreen paleGreen seaGreen mediumSeaGreen springGreen mediumSpringGreen aquamarine mediumAquamarine turquoise mediumTurquoise lightSeaGreen lightSlateGray slateGray darkSlateGray " +
                "teal darkCyan lightCyan mintCream honeydew azure paleTurquoise darkTurquoise cadetBlue powderBlue softBlue lightBlue deepSkyBlue skyBlue " +
                "lightSkyBlue steelBlue dodgerBlue lightSteelBlue ghostWhite aliceBlue lavender cornflowerBlue royalBlue navyBlue midnightBlue darkBlue mediumBlue slateBlue " +
                "lightSlateBlue mediumSlateBlue darkSlateBlue mediumPurple rebeccaPurple blueViolet indigo purple darkOrchid darkViolet mediumOrchid darkMagenta violet plum " +
                "thistle orchid lavenderBlush seashell blanchedAlmond papayaWhip cornsilk ivory linen floralWhite antiqueWhite oldLace mistyRose snow";
            var result = new JArray();
            foreach (var name in names.Split(' '))
            {
                var member = typeof(Color).GetProperty(name, BindingFlags.Public | BindingFlags.Static);
                if (member?.GetValue(null) is Color value) result.Add(new JArray(name, Hex(value)));
            }
            return result;
        }
#endif

        static IEnumerable<string> NamedIcons(ILGraph.Data data)
        {
            foreach (var m in data.methods)
            {
                for (int i = 1; i < m.code.Length; ++i)
                {
                    if (!m.code[i].StartsWith("call ", StringComparison.Ordinal) ||
                        !int.TryParse(m.code[i].Substring(5), out int index) || index < 0 || index >= data.methods.Length) continue;
                    var called = data.methods[index];
                    if (called.owner != "UnityEditor.EditorGUIUtility" ||
                        (called.name != "IconContent" && called.name != "TrIconContent")) continue;
                    int arg = i - called.args.Length;
                    if (arg >= 0 && m.code[arg].StartsWith("ldstr ", StringComparison.Ordinal))
                        yield return m.code[arg].Substring(6);
                }
            }
        }

        string EntityIcon(Object target)
        {
            Type type = target.GetType();
            // Avoid asset-preview rendering. In particular ObjectContent(texture)
            // can return the actual texture in place of the editor's type icon.
            var icon = target is Component || target is GameObject || target is MonoScript
                ? EditorGUIUtility.ObjectContent(target, type)?.image as Texture2D : null;
            if (!icon || AssetDatabase.GetAssetPath(icon).StartsWith("Assets/", StringComparison.Ordinal))
                icon = AssetPreview.GetMiniTypeThumbnail(type);
            if (!icon) icon = EditorGUIUtility.ObjectContent(null, type)?.image as Texture2D;
            if (!icon || icon == target) return target is MonoBehaviour ? "cs Script Icon" : type.Name + " Icon";
            string name = icon.name;
            if (name.StartsWith("d_", StringComparison.Ordinal)) name = name.Substring(2);
            if (name.Length == 0) name = type.Name + " Icon";
            used[name] = icon;
            return name;
        }

        JObject ReadTheme(bool pro)
        {
            var icons = new JObject();
            var styles = new JObject();
            // GUIUtility indices correspond to GameSkin (0), LightSkin (1), DarkSkin (2).
            // In batch mode EditorSkin.Inspector can select LightSkin under the dark editor theme.
            var skin = LoadSkin?.Invoke(null, new object[] { pro ? 2 : 1 }) as GUISkin;
            if (!skin && pro == dark) skin = EditorGUIUtility.GetBuiltinSkin(EditorSkin.Inspector);
            if (skin)
            {
                if (string.IsNullOrEmpty(family)) family = skin.font ? skin.font.name : "";
                var catalog = PaintCatalog.TryCreate(this, pro);
                foreach (string key in StyleNames)
                {
                    var style = skin.FindStyle(key);
                    if (style == null) continue;
                    var output = ReadStyle(style);
                    catalog?.Apply(key, output);
                    styles[key] = output;
                }
            }

            foreach (string key in IconNames.Concat(used.Keys).Distinct())
            {
                Texture2D tex = null;
                if (LoadIcon != null) tex = LoadIcon.Invoke(null, new object[] { key, pro ? 1 : 0 }) as Texture2D;
                if (!tex) used.TryGetValue(key, out tex);
                if (!tex) continue;
                var id = TextureId(tex);
                if (id != null) icons[key] = id;
            }
            return new JObject {
                ["theme"] = pro ? "dark" : "light", ["fontFamily"] = family,
                ["icons"] = icons, ["styles"] = styles
            };
        }

        // Current editor versions draw many IMGUI controls using the native style
        // catalog on top of their GUISkin entries. Its background image may only be
        // the glyph (for example a popup arrow), not the legacy nine-slice texture.
        sealed class PaintCatalog
        {
            const BindingFlags Instance = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
            readonly object catalog;
            readonly Type stateType;
            readonly MethodInfo block, valid, color, number, image, rect;
            readonly object nil;
            readonly FieldInfo[] sides;
            readonly PortableSkin source;

            public static PaintCatalog TryCreate(PortableSkin source, bool pro)
            {
                if (ResourcesType == null) return null;
                try { return new PaintCatalog(source, pro); }
                catch (Exception) { return null; } // Private API varies by editor release.
            }

            PaintCatalog(PortableSkin source, bool pro)
            {
                this.source = source;
                if (pro == source.dark) catalog = ResourcesType.GetProperty("styleCatalog", Static).GetValue(null);
                else
                {
                    // Build an independent catalog from editor-owned sheets. Never
                    // change the user's editor preference or the current skin.
                    var paths = (IEnumerable<string>)ResourcesType.GetMethod("GetDefaultStyleCatalogPaths", Static).Invoke(null, null);
                    var alternate = paths.Select(p => p.Replace(pro ? "/light.uss" : "/dark.uss",
                        pro ? "/dark.uss" : "/light.uss")).ToArray();
                    catalog = ResourcesType.GetMethod("LoadCatalog", Static, null, new[]{ typeof(string[]) }, null)
                        .Invoke(null, new object[] { alternate });
                }
                var assembly = ResourcesType.Assembly;
                stateType = assembly.GetType("UnityEditor.StyleSheets.StyleState");
                var rt = assembly.GetType("UnityEditor.StyleSheets.StyleRect");
                block = catalog.GetType().GetMethod("GetStyle", Instance, null, new[]{typeof(string),stateType.MakeArrayType()}, null);
                var type = block.ReturnType;
                valid = type.GetMethod("IsValid", Instance);
                color = type.GetMethod("GetColor", Instance, null, new[]{typeof(string),typeof(Color)},null);
                number = type.GetMethod("GetFloat", Instance, null, new[]{typeof(string),typeof(float)},null);
                image = type.GetMethod("GetTexture", Instance, null, new[]{typeof(string)},null);
                if (rt != null)
                {
                    rect = type.GetMethod("GetRect", Instance, null, new[]{typeof(string),rt},null);
                    nil = rt.GetField("Nil", Static)?.GetValue(null);
                    sides = new[]{"left","right","top","bottom"}.Select(s=>rt.GetField(s, Instance)).ToArray();
                }
            }

            static string Selector(string name)
            {
                switch (name)
                {
                    case "textfield": return "TextField";
                    case "textarea": return "TextArea";
                    case "toggle": return "Toggle";
                    case "button": return "Button";
                    case "label": return "Label";
                    case "minibutton": return "MiniButton";
                    case "box": return "Box";
                    default: return name.Replace(' ', '-');
                }
            }

            Array StatesFor(int index)
            {
                var states = new List<object>();
                string key = new[] {"normal", "hover", "active", "focus"}[index % 4];
                object normal = Enum.Parse(stateType, "normal");
                object check = Enum.Parse(stateType, "checked");
                object current = Enum.Parse(stateType, key);
                if (index >= 4 && key != "normal")
                    states.Add(Enum.ToObject(stateType, Convert.ToInt64(current) | Convert.ToInt64(check)));
                if (index >= 4) states.Add(check);
                if (key != "normal") states.Add(current);
                states.Add(normal);
                Array values = Array.CreateInstance(stateType, states.Count);
                for (int i = 0; i < states.Count; ++i) values.SetValue(states[i], i);
                return values;
            }

            void ReadColor(object style, JObject entry, string property, string json)
            {
                var marker = new Color(-1, -1, -1, -1);
                var result = (Color)color.Invoke(style, new object[] {property, marker});
                if (result.a >= 0) entry[json] = Hex(result);
            }

            void ReadSize(object style, JObject entry, string property, string json)
            {
                float n = (float)number.Invoke(style, new object[] {property, -1f});
                if (n >= 0 && !float.IsInfinity(n)) { entry[json] = n; return; }
                if (nil == null || rect == null) return;
                var value = rect.Invoke(style, new[]{property, nil});
                if (value.Equals(nil)) return;
                var sizes = sides.Select(f => (float)f.GetValue(value)).ToArray();
                if (sizes.All(x => x >= 0 && x <= 1024))
                {
                    entry[json] = sizes[0];
                    if (sizes.Any(s => s != sizes[0])) entry[json + "s"] = new JArray(sizes);
                }
            }

            public void Apply(string name, JObject output)
            {
                var paint = new JObject();
                try
                {
                    for (int i = 0; i < States.Length; ++i)
                    {
                        object style = block.Invoke(catalog, new object[]{Selector(name), StatesFor(i)});
                        if (!(bool)valid.Invoke(style, null)) break;
                        var data = new JObject();
                        ReadColor(style, data, "background-color", "backgroundColor");
                        ReadColor(style, data, "border-color", "borderColor");
                        ReadColor(style, data, "color", "color");
                        ReadSize(style, data, "border-radius", "borderRadius");
                        ReadSize(style, data, "border-width", "borderWidth");
                        var tex = image.Invoke(style, new object[] {"background-image"}) as Texture2D;
                        string id = source.TextureId(tex);
                        if (id != null) data["image"] = id;
                        if (data.Count != 0) paint[States[i]] = data;
                    }
                }
                catch (Exception) { /* Fall back to the exported GUIStyle. */ }
                if (paint.Count > 0) output["paint"] = paint;
            }
        }

        static JArray Sides(RectOffset v) => new JArray(v.left, v.right, v.top, v.bottom);
        static string Hex(Color color) => "#" + ColorUtility.ToHtmlStringRGBA(color);

        JObject ReadStyle(GUIStyle style)
        {
            var colors = new JObject();
            var data = new JObject {
                ["fontFamily"] = style.font ? style.font.name : family,
                ["fontSize"] = style.fontSize, ["fontStyle"] = style.fontStyle.ToString(),
                ["fixedWidth"] = style.fixedWidth, ["fixedHeight"] = style.fixedHeight,
                ["alignment"] = style.alignment.ToString(), ["wordWrap"] = style.wordWrap,
                ["contentOffset"] = new JArray(style.contentOffset.x, style.contentOffset.y),
                ["textColor"] = Hex(style.normal.textColor), ["colors"] = colors,
                ["margin"] = Sides(style.margin), ["padding"] = Sides(style.padding),
                ["overflow"] = Sides(style.overflow), ["border"] = Sides(style.border)
            };
            var states = new[] { style.normal, style.hover, style.active, style.focused,
                style.onNormal, style.onHover, style.onActive, style.onFocused };
            for (int i = 0; i < states.Length; ++i)
            {
                var state = states[i];
                colors[States[i]] = Hex(state.textColor);
                var id = TextureId(state.background);
                if (id != null) data[States[i]] = id;
            }
            return data;
        }

        string TextureId(Texture2D texture)
        {
            if (!texture || texture.width < 1 || texture.height < 1) return null;
            int key = texture.GetInstanceID();
            if (textureIds.TryGetValue(key, out string id)) return id;
            byte[] bytes = null;
            try
            {
                if (texture.isReadable && texture.format == TextureFormat.RGBA32)
                    bytes = ImageConversion.EncodeToPNG(texture);
                else if (SystemInfo.supportsAsyncGPUReadback &&
#if UNITY_6000_0_OR_NEWER
                         SystemInfo.IsFormatSupported(texture.graphicsFormat, GraphicsFormatUsage.ReadPixels))
#else
                         SystemInfo.IsFormatSupported(texture.graphicsFormat, FormatUsage.ReadPixels))
#endif
                {
                    // Importer read/write is off for most editor textures. Read the
                    // source asset itself; no window, screen or render pass is involved.
                    var request = AsyncGPUReadback.Request(texture, 0, TextureFormat.RGBA32);
                    request.WaitForCompletion();
                    if (!request.hasError)
                        bytes = ImageConversion.EncodeArrayToPNG(request.GetData<byte>().ToArray(),
                            GraphicsFormat.R8G8B8A8_UNorm, (uint)texture.width, (uint)texture.height);
                }
                else if (texture.isReadable) bytes = ImageConversion.EncodeToPNG(texture);
            }
            catch (UnityException) { /* A missing native format is handled by the web fallback. */ }
            if (bytes == null || bytes.Length == 0)
            {
                ++unavailable;
                return textureIds[key] = null;
            }
            var png = "data:image/png;base64," + Convert.ToBase64String(bytes);
            if (!encoded.TryGetValue(png, out id))
            {
                id = "t" + textures.Count;
                encoded.Add(png, id);
                textures[id] = png;
                sizes[id] = new JArray(texture.width, texture.height);
            }
            return textureIds[key] = id;
        }

        void EmbedFonts(JObject skin)
        {
            // Use the editor's bundled open font only when its accompanying license
            // is present. Never include a user's installed or project-specific fonts.
            if (!string.Equals(family, "Inter", StringComparison.OrdinalIgnoreCase)) return;
            string folder = Path.Combine(EditorApplication.applicationContentsPath, "Resources", "Fonts");
            string license = Path.Combine(folder, "Inter-LICENSE.txt");
            if (!File.Exists(license)) return;
            var fonts = new JArray();
            foreach (string face in new[] { "Regular", "SemiBold" })
            {
                string stem = Path.Combine(folder, "Inter-" + face);
                string ext = File.Exists(stem + ".ttf") ? "ttf" : "otf";
                string path = stem + "." + ext;
                if (!File.Exists(path)) continue;
                fonts.Add(new JObject {
                    ["family"] = family, ["weight"] = face == "Regular" ? 400 : 600, ["style"] = "normal",
                    ["src"] = "data:font/" + ext + ";base64," + Convert.ToBase64String(File.ReadAllBytes(path))
                });
            }
            if (fonts.Count == 0) return;
            skin["fontLicense"] = File.ReadAllText(license);
            skin["fonts"] = fonts;
            // TextCore's glyphs reflect the font bundled with this exact editor.
            // Older platforms may not provide the low-level rasterizer.
            var glyphs = new JArray();
            foreach (var face in new [] { "Regular", "SemiBold" }) {
                foreach (var size in face == "Regular" ? new[] { 12, 10, 13 } : new[] { 12, 10 }) {
                    try {
                        var atlas = PortableGlyphs.Build(face, size, false);
                        if (atlas != null) glyphs.Add(JObject.FromObject(atlas));
                    }
                    catch (Exception) { /* The CSS font embedded above is also usable. */ }
                }
            }
            if (glyphs.Count > 0) skin["glyphs"] = glyphs;
        }
    }
}
