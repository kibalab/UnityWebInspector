using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Kiba.WebInspector.Portable
{
    /// <summary>Export a selected hierarchy, the objects it refers to and reachable managed editor methods.</summary>
    public static partial class PortableExporter
    {
        const string Menu = "Tools/Web Inspector/Export Web Inspector (Portable)";

        [MenuItem(Menu, true)]
        static bool CanExport() => SelectedRoot();

        static Object SelectedRoot()
        {
            bool Valid(Object o) => o is GameObject || o is Material || o is ScriptableObject;
            return Valid(Selection.activeObject) ? Selection.activeObject :
                Selection.activeGameObject ? Selection.activeGameObject : Selection.objects.FirstOrDefault(Valid);
        }

        [MenuItem(Menu)]
        static void ExportSelected()
        {
            Object root = SelectedRoot();
            ExportSelection(root, Selection.objects.Where(o => o != root && EditorUtility.IsPersistent(o)).ToArray());
        }

        static void ExportSelection(Object root, Object[] assets)
        {
            var folder = EditorUtility.SaveFolderPanel("Export Web Inspector (Portable)", "", root.name);
            if (string.IsNullOrEmpty(folder)) return;
            var runtime = RuntimeFolder();
            var files = RuntimeFiles(runtime).Append("inspector.json");
            var collisions = files.Where(file => File.Exists(Path.Combine(folder, file))).ToArray();
            if (collisions.Length > 0)
            {
                string message = "These files already exist in " + folder + "\n\n" + string.Join("\n", collisions);
                if (!EditorUtility.DisplayDialog("Replace existing files?", message, "Replace files", "Cancel")) return;
            }
            WriteExport(root, folder, assets);
            Debug.Log("Exported portable web inspector to " + folder, root);
        }

        static string RuntimeFolder()
        {
            var package = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(PortableExporter).Assembly);
            string runtime = Path.Combine(package?.resolvedPath ?? "Packages/com.kibalab.web-inspector", "WebRuntime~");
            if (!File.Exists(Path.Combine(runtime, "index.html")))
                throw new DirectoryNotFoundException("The package's WebRuntime~/index.html is missing.");
            return Path.GetFullPath(runtime) + Path.DirectorySeparatorChar;
        }

        static IEnumerable<string> RuntimeFiles(string source) =>
            Directory.EnumerateFiles(source)
                .Select(Path.GetFileName)
                .Where(name => !name.StartsWith(".", StringComparison.Ordinal) &&
                    (name == "index.html" || name.EndsWith(".js", StringComparison.Ordinal) ||
                     name.EndsWith(".css", StringComparison.Ordinal)));

        public static void Export(GameObject root, string folder) => WriteExport(root, folder);
        public static void Export(Material root, string folder) => WriteExport(root, folder);
        public static void Export(ScriptableObject root, string folder) => WriteExport(root, folder);
        public static void Export(Object root, string folder, params Object[] assets) => WriteExport(root, folder, assets);

        static void WriteExport(Object root, string folder, Object[] assets = null)
        {
            if (string.IsNullOrWhiteSpace(folder)) throw new ArgumentException("Choose an output folder.", nameof(folder));
            string output = Path.GetFullPath(folder);
            string source = RuntimeFolder();
            if ((output + Path.DirectorySeparatorChar).StartsWith(source, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Choose an output folder outside WebRuntime~.");
            var data = Build(root, assets);
            Directory.CreateDirectory(output);
            foreach (string file in RuntimeFiles(source))
            {
                string destination = Path.Combine(output, file);
                Directory.CreateDirectory(Path.GetDirectoryName(destination));
                File.Copy(Path.Combine(source, file), destination, true);
            }
            using var text = new StreamWriter(Path.Combine(output, "inspector.json"), false, new UTF8Encoding(false));
            using var json = new JsonTextWriter(text);
            data.WriteTo(json);
        }

        public static JObject Build(GameObject root)
        {
            if (!root) throw new ArgumentNullException(nameof(root));
            return new Scene().Build(root);
        }

        public static JObject Build(Material root)
        {
            if (!root) throw new ArgumentNullException(nameof(root));
            return new Scene().Build(null, material: root);
        }

        public static JObject Build(Object root, params Object[] assets)
        {
            if (!root || !(root is GameObject || root is ScriptableObject || root is Material))
                throw new ArgumentException("Select a GameObject, Material or ScriptableObject.", nameof(root));
            return new Scene().Build(root as GameObject, material:root as Material, asset:root as ScriptableObject, extras:assets);
        }

        sealed partial class Scene
        {
            readonly ILGraph graph = new ILGraph();
            readonly Queue<Object> pending = new Queue<Object>();
            readonly HashSet<int> known = new HashSet<int>();
            readonly HashSet<int> hierarchy = new HashSet<int>();
            readonly JArray objects = new JArray();
            readonly Dictionary<GameObject, JObject> owners = new Dictionary<GameObject, JObject>();
            readonly JArray drawers = new JArray();
            readonly JArray warnings = new JArray();
            readonly JObject textureIcons = new JObject();

            bool registryOnly;

            public JObject Build(GameObject root, ScriptableObject[] registries = null, Material material = null,
                ScriptableObject asset = null, Object[] extras = null)
            {
                if (material) Reference(material);
                else if (asset) Reference(asset);
                else foreach (var transform in root.GetComponentsInChildren<Transform>(true))
                {
                    hierarchy.Add(Reference(transform.gameObject));
                    foreach (var item in transform.GetComponents<Component>())
                    {
                        if (item) Reference(item);
                        else warnings.Add("Missing script on " + transform.name);
                    }
                }
                IncludeAssets(extras);
                while (pending.Count != 0) objects.Add(Entity(pending.Dequeue()));
                if (registries != null)
                {
                    foreach (var registry in registries) Reference(registry);
                    registryOnly = true;
                    while (pending.Count != 0) objects.Add(Entity(pending.Dequeue()));
                    registryOnly = false;
                }
                var compiled = graph.Build();
                if (registries == null)
                {
                    var matched = Registries(compiled).ToArray();
                    if (matched.Length > 0) return new Scene().Build(root, matched, material, asset, extras);
                }
                // Multiple references to a prefab can be found at different depths in the queue.
                // Reconstruct owner lists in native component order once all target IDs are known.
                foreach (var owner in owners)
                {
                    foreach (var item in owner.Key.GetComponents<Component>())
                        if (item && known.Contains(item.GetInstanceID()))
                            ((JArray)owner.Value["components"]).Add(item.GetInstanceID());
                }

                var result = new JObject {
                    ["version"] = Application.unityVersion,
                    ["theme"] = EditorGUIUtility.isProSkin ? "dark" : "light",
                    ["width"] = 552, ["labelWidth"] = 200,
                    ["lineHeight"] = EditorGUIUtility.singleLineHeight,
                    ["spacing"] = EditorGUIUtility.standardVerticalSpacing,
                    ["pixelsPerPoint"] = EditorGUIUtility.pixelsPerPoint,
                    ["skin"] = new PortableSkin().Read(objects, compiled),
                    ["styles"] = StyleMetrics(),
                    ["root"] = material ? material.GetInstanceID() : asset ? asset.GetInstanceID() : root.GetInstanceID(),
                    ["tags"] = new JArray(UnityEditorInternal.InternalEditorUtility.tags),
                    ["folders"] = new JArray(folders), ["templates"] = templates,
                    ["objects"] = objects, ["drawers"] = drawers, ["warnings"] = warnings,
                    ["il"] = JObject.FromObject(compiled)
                };
                if (textureIcons.Count > 0) result["textureIcons"] = textureIcons;
                return result;
            }

            int Reference(Object target)
            {
                if (!target) return 0;
                int id = target.GetInstanceID();
                // Do not expand the selection through unrelated registry entries.
                if (registryOnly && !known.Contains(id) && !(target is MonoScript)) return 0;
                if (known.Add(id))
                {
                    graph.Register(target.GetType());
                    pending.Enqueue(target);
                }
                return id;
            }

            static string AssetPath(Object obj)
            {
                var path = AssetDatabase.GetAssetPath(obj);
                if (string.IsNullOrEmpty(path) && (obj is GameObject || obj is Component))
                {
                    var source = PrefabUtility.GetCorrespondingObjectFromSource(obj);
                    if (source) path = AssetDatabase.GetAssetPath(source);
                }
                if (string.IsNullOrEmpty(path)) return "";
                path = path.Replace('\\', '/');
                return path.StartsWith("Assets/", StringComparison.Ordinal) ||
                    path.StartsWith("Packages/", StringComparison.Ordinal) ? path : "";
            }

            JObject Entity(Object obj)
            {
                var type = obj.GetType();
                var fields = new JArray();
                var data = new JObject {
                    ["id"] = obj.GetInstanceID(), ["type"] = ILGraph.Name(type), ["name"] = obj.name,
                    ["assetPath"] = AssetPath(obj), ["gameObject"] = 0, ["parent"] = 0, ["components"] = new JArray(), ["children"] = new JArray(),
                    ["fields"] = fields, ["editor"] = "", ["editorCtor"] = -1, ["onEnable"] = -1,
                    ["onGUI"] = -1, ["createGUI"] = -1, ["onValidate"] = -1
                };
                if (!string.IsNullOrEmpty((string)data["assetPath"]))
                {
                    data["assetGuid"] = AssetDatabase.AssetPathToGUID((string)data["assetPath"]);
                    if (projectAssets.Contains(obj.GetInstanceID()))
                        data["labels"] = new JArray(AssetDatabase.GetLabels(obj));
                }
                if (obj is GameObject go)
                {
                    bool selected = hierarchy.Contains(go.GetInstanceID());
                    data["active"] = go.activeSelf;
                    data["layer"] = go.layer;
                    data["tag"] = go.tag;
                    data["staticFlags"] = (int)GameObjectUtility.GetStaticEditorFlags(go);
                    data["external"] = !selected;
                    if (!selected) Reference(go.transform);
                    if (selected)
                    {
                        var parent = go.transform.parent;
                        if (parent && hierarchy.Contains(parent.gameObject.GetInstanceID()))
                            data["parent"] = parent.gameObject.GetInstanceID();
                        foreach (Transform child in go.transform)
                            ((JArray)data["children"]).Add(child.gameObject.GetInstanceID());
                    }
                    owners.Add(go, data);
                    return data;
                }
                if (obj is Texture texture)
                {
                    data["width"] = texture.width;
                    data["height"] = texture.height;
                    if (obj is Texture2D map && projectAssets.Contains(obj.GetInstanceID()) && textureIcons[Format(obj.GetInstanceID())] == null)
                        textureIcons[Format(obj.GetInstanceID())] = MaterialThumbnail.MapIcon(map);
                    return data;
                }
                if (obj is Component component)
                {
                    data["gameObject"] = Reference(component.gameObject);
                    data["title"] = ObjectNames.GetInspectorTitle(component);
                    data["expanded"] = UnityEditorInternal.InternalEditorUtility.GetIsInspectorExpanded(component);
                    // A Behaviour can have an enabled value yet have no visible
                    // enable toggle. Let the current Unity version decide.
                    data["hasEnableToggle"] = EditorUtility.GetObjectEnabled(component) >= 0;
                    data["external"] = !hierarchy.Contains(component.gameObject.GetInstanceID());
                    if (component is Behaviour behaviour) data["enabled"] = behaviour.enabled;
                    else if (component is Renderer renderer) data["enabled"] = renderer.enabled;
                    else if (component is Collider collider) data["enabled"] = collider.enabled;
                }
                if (obj is Component || obj is ScriptableObject)
                {
                    if (obj is ScriptableObject) data["scriptable"] = true;
                    AddEditor(type, data);
                    AddContexts(type, data);
                    if (obj is ScriptableObject && !registryOnly) Template(type);
                    data["onValidate"] = Method(type, "OnValidate");
                    ReadProperties(obj, fields);
                }
                else if (obj is Material material && material.shader)
                {
                    data["shader"] = material.shader.name;
                    ReadMaterial(material, fields, data);
                }
                return data;
            }

            static JObject StyleMetrics()
            {
                var result = new JObject();
                // EditorStyles' current skin can still be null for an early -executeMethod.
                var skin = EditorGUIUtility.GetBuiltinSkin(EditorSkin.Inspector);
                if (!skin) return result;
                foreach (var name in new[] { "ControlLabel", "textfield", "toolbarbutton" })
                {
                    var style = skin.FindStyle(name);
                    if (style == null || string.IsNullOrEmpty(style.name)) continue;
                    result[style.name] = new JObject {
                        ["fontSize"] = style.fontSize, ["fontStyle"] = style.fontStyle.ToString(),
                        ["fixedWidth"] = style.fixedWidth, ["fixedHeight"] = style.fixedHeight,
                        ["textColor"] = "#" + ColorUtility.ToHtmlStringRGBA(style.normal.textColor),
                        ["padding"] = Sides(style.padding), ["margin"] = Sides(style.margin)
                    };
                }
                return result;
            }

            static JArray Sides(RectOffset side) => new JArray(side.left, side.right, side.top, side.bottom);
        }
    }
}
