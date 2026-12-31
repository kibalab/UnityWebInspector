using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Kiba.WebInspector.Portable
{
    public static partial class PortableExporter
    {
        const string WithFolder = "Tools/Web Inspector/Export with Project Folder...";
        [MenuItem(WithFolder, true)] static bool CanIncludeFolder() => CanExport();
        [MenuItem(WithFolder)]
        static void ExportWithFolder()
        {
            var root = SelectedRoot();
            string path = EditorUtility.OpenFolderPanel("Include project assets recursively", Application.dataPath, "");
            if (string.IsNullOrEmpty(path)) return;
            string relative = FileUtil.GetProjectRelativePath(path);
            if (string.IsNullOrEmpty(relative) && Path.GetFullPath(path) == Path.GetFullPath(Application.dataPath))
                relative = "Assets";
            if (!(relative == "Assets" || relative.StartsWith("Assets/", StringComparison.Ordinal)) ||
                !AssetDatabase.IsValidFolder(relative))
            {
                EditorUtility.DisplayDialog("Project folder", "Choose a folder inside this project's Assets.", "OK");
                return;
            }
            ExportSelection(root, new[] {AssetDatabase.LoadMainAssetAtPath(relative)});
        }

        sealed partial class Scene
        {
            readonly SortedSet<string> folders = new SortedSet<string>(StringComparer.Ordinal);
            readonly HashSet<int> projectAssets = new HashSet<int>();
            readonly JObject templates = new JObject();
            readonly Dictionary<Type, string[]> choices = new Dictionary<Type, string[]>();
            void IncludeAssets(Object[] items)
            {
                if (items == null) return;
                var paths = new SortedSet<string>(StringComparer.Ordinal);
                foreach (var item in items.Where(x => x))
                {
                    string path = AssetPath(item);
                    if (AssetDatabase.IsValidFolder(path))
                    {
                        folders.Add(path);
                        foreach (string guid in AssetDatabase.FindAssets("", new[] {path}))
                            paths.Add(AssetDatabase.GUIDToAssetPath(guid));
                    }
                    else AddProjectAsset(item);
                }
                foreach (string path in paths)
                    if (AssetDatabase.IsValidFolder(path)) folders.Add(path);
                    else if (!string.IsNullOrEmpty(path))
                    {
                        var main = AssetDatabase.LoadMainAssetAtPath(path);
                        if (main) AddProjectAsset(main);
                        if (main is SceneAsset) continue;
                        foreach (var sub in AssetDatabase.LoadAllAssetRepresentationsAtPath(path))
                            if (sub && sub != main && !(sub is Component)) AddProjectAsset(sub);
                    }
            }

            void AddProjectAsset(Object item)
            {
                if (!projectAssets.Add(item.GetInstanceID())) return;
                Reference(item);
                if (item is GameObject go)
                    foreach (var component in go.GetComponents<Component>()) if (component) Reference(component);
            }

            // Register entry points only. Never call user callbacks or constructors during export.
            void AddContexts(Type type, JObject data)
            {
                var menu = new Dictionary<string, JObject>();
                for (var current = type; ILGraph.IsUserType(current); current = current.BaseType)
                foreach (var method in current.GetMethods(Instance | BindingFlags.DeclaredOnly))
                {
                    if (method.GetParameters().Length != 0 || method.ContainsGenericParameters) continue;
                    foreach (var a in method.GetCustomAttributes<ContextMenu>(false))
                    {
                        if (!menu.TryGetValue(a.menuItem, out var entry))
                            menu[a.menuItem] = entry = new JObject {["label"] = a.menuItem};
                        string key = a.validate ? "validate" : "method";
                        if (entry[key] == null) entry[key] = graph.Add(method);
                        if (!a.validate) entry["priority"] = a.priority;
                    }
                }
                if (menu.Count > 0) data["contextMenu"] = new JArray(menu.Values.Where(x => x["method"] != null)
                    .OrderBy(x => (int?)x["priority"] ?? 0));
            }

            static bool Concrete(Type type) => type != null && !type.IsAbstract && !type.IsInterface &&
                !type.ContainsGenericParameters && !type.IsGenericType && ILGraph.IsUserType(type);
            static bool ScriptAsset(Type type) => typeof(ScriptableObject).IsAssignableFrom(type) &&
                !typeof(Editor).IsAssignableFrom(type) && !typeof(EditorWindow).IsAssignableFrom(type);

            string[] Variants(Type type, bool managed)
            {
                if (choices.TryGetValue(type, out var ids)) return ids;
                IEnumerable<Type> types = new[] {type};
                if (type != typeof(object) && type != typeof(ScriptableObject))
                    types = types.Concat(TypeCache.GetTypesDerivedFrom(type));
                var valid = types.Where(t => Concrete(t) && (managed ?
                    t.IsSerializable && !t.IsValueType && !typeof(Object).IsAssignableFrom(t) : ScriptAsset(t)))
                    .Distinct().OrderBy(ILGraph.Name, StringComparer.Ordinal).ToArray();
                choices[type] = ids = valid.Select(ILGraph.Name).ToArray();
                foreach (Type t in valid) Template(t);
                return ids;
            }

            void DescribeSlot(JObject prop, Type type, bool managed, FieldInfo field)
            {
                if (field != null)
                {
                    foreach (var attr in field.GetCustomAttributes<ContextMenuItemAttribute>(false))
                    {
                        int id = Method(field.DeclaringType, attr.function);
                        if (id < 0) continue;
                        if (prop["contextMenu"] == null) prop["contextMenu"] = new JArray();
                        ((JArray)prop["contextMenu"]).Add(new JObject { ["label"] = attr.name, ["method"] = id });
                    }
                }
                if (type.IsArray || type.IsGenericType && type.GetGenericTypeDefinition() == typeof(List<>))
                {
                    var element = type.IsArray ? type.GetElementType() : type.GetGenericArguments()[0];
                    var item = Schema(element, "data", managed);
                    DescribeSlot(item, element, managed, null);
                    item["drawer"] = Drawer(element);
                    prop["element"] = item;
                }
                else if (managed)
                {
                    prop["declaredType"] = ILGraph.Name(type);
                    prop["variants"] = new JArray(Variants(type, true));
                }
                else if (ScriptAsset(type)) prop["variants"] = new JArray(Variants(type, false));
                else if (Concrete(type) && type.IsSerializable && !type.IsEnum && !typeof(Object).IsAssignableFrom(type))
                    Template(type);
            }

            JObject Schema(Type t, string name, bool managed)
            {
                bool array = t.IsArray || t.IsGenericType && t.GetGenericTypeDefinition() == typeof(List<>);
                string kind = array ? "Generic" : managed ? "ManagedReference" :
                    typeof(Object).IsAssignableFrom(t) ? "ObjectReference" : t == typeof(string) ? "String" :
                    t == typeof(bool) ? "Boolean" : t.IsEnum ? "Enum" : t == typeof(float) || t == typeof(double) ? "Float" :
                    t.IsPrimitive ? "Integer" : t == typeof(Color32) ? "Color" :
                    t.Namespace == "UnityEngine" ? t.Name : "Generic";
                var p = Property(name, ObjectNames.NicifyVariableName(name), t, kind, kind == "String" || kind == "Generic" ? "" : "0");
                p["isArray"] = array;
                if (managed && !array) p["managedReferenceId"] = "-2";
                if (t.IsEnum)
                {
                    string[] names = Enum.GetNames(t);
                    p["enumNames"] = new JArray(names);
                    p["options"] = new JArray(names.Select(ObjectNames.NicifyVariableName));
                    p["optionValues"] = new JArray(names.Select(n => Format(t.GetField(n).GetRawConstantValue())));
                }
                return p;
            }

            void Template(Type type)
            {
                string key = ILGraph.Name(type);
                if (!Concrete(type) || templates[key] != null) return;
                graph.Register(type);
                var fields = new JArray();
                var schema = new JObject { ["type"] = key, ["fields"] = fields, ["ctor"] = Constructor(type) };
                templates[key] = schema; // break recursive field declarations
                if (ScriptAsset(type))
                {
                    var attr = type.GetCustomAttribute<CreateAssetMenuAttribute>();
                    schema["asset"] = true;
                    schema["label"] = string.IsNullOrEmpty(attr?.menuName) ? ObjectNames.NicifyVariableName(type.Name) : attr.menuName;
                    schema["fileName"] = string.IsNullOrEmpty(attr?.fileName) ? "New " + ObjectNames.NicifyVariableName(type.Name) : attr.fileName;
                    schema["onValidate"] = Method(type, "OnValidate");
                    AddEditor(type, schema);
                    AddContexts(type, schema);
                }
                var chain = new Stack<Type>();
                for (Type t = type; ILGraph.IsUserType(t); t = t.BaseType) chain.Push(t);
                foreach (var t in chain)
                foreach (var f in t.GetFields(Instance | BindingFlags.DeclaredOnly))
                {
                    var ft = f.FieldType;
                    bool managed = f.IsDefined(typeof(SerializeReference), false);
                    if (f.IsInitOnly || f.IsNotSerialized || f.IsLiteral || typeof(Delegate).IsAssignableFrom(ft) ||
                        (!f.IsPublic && !managed && !f.IsDefined(typeof(SerializeField), false)) ||
                        (ft.IsGenericType && ft.GetGenericTypeDefinition() != typeof(List<>)) ||
                        (!managed && !ft.IsSerializable && !typeof(Object).IsAssignableFrom(ft) && !ft.IsArray &&
                         !(ft.IsValueType && ft.Namespace == "UnityEngine"))) continue;
                    var prop = Schema(ft, f.Name, managed);
                    Decorate(prop, f);
                    DescribeSlot(prop, ft, managed, f);
                    if ((int)prop["drawer"] < 0) prop["drawer"] = Drawer(ft);
                    fields.Add(prop);
                }
            }
        }
    }
}
