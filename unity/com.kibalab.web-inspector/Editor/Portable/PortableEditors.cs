using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

namespace Kiba.WebInspector.Portable
{
    public static partial class PortableExporter
    {
        sealed partial class Scene
        {
            const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            static readonly MethodInfo FindEditor = typeof(Editor).Assembly.GetType("UnityEditor.CustomEditorAttributes")
                ?.GetMethod("FindCustomEditorTypeByType", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public,
                    null, new[] { typeof(Type), typeof(bool) }, null);
            readonly Dictionary<Type, int> drawerIds = new Dictionary<Type, int>();
            readonly Dictionary<Type, Type> editors = new Dictionary<Type, Type>();
            readonly Dictionary<Type, Type> propertyDrawers = new Dictionary<Type, Type>();

            int Method(Type type, string name, params Type[] args)
            {
                if (type == null) return -1;
                for (var t = type; t != null && ILGraph.IsUserType(t); t = t.BaseType)
                {
                    var method = t.GetMethod(name, Instance | BindingFlags.DeclaredOnly, null, args, null);
                    if (method != null) return graph.Add(method);
                }
                return -1;
            }

            int Constructor(Type type) => graph.Add(type.GetConstructor(Instance, null, Type.EmptyTypes, null));

            void AddEditor(Type type, JObject data)
            {
                if (!editors.TryGetValue(type, out var editor))
                {
                    // Let Unity resolve inspector precedence without instantiating an editor
                    // and executing its OnEnable during export.
                    editor = FindEditor != null ? (Type)FindEditor.Invoke(null, new object[] {type, false})
                        : FindCustomType<CustomEditor, Editor>(type);
                    if (IsOdinHost(editor)) editor = FindCustomType<CustomEditor, Editor>(type);
                    editors[type] = editor;
                }
                if (editor == null || !ILGraph.IsUserType(editor))
                {
                    if (typeof(MonoBehaviour).IsAssignableFrom(type)) AddAttributeInspector(type, data);
                    return;
                }
                graph.Register(editor);
                data["editor"] = ILGraph.Name(editor);
                data["editorCtor"] = Constructor(editor);
                data["onEnable"] = Method(editor, "OnEnable");
                data["onGUI"] = Method(editor, "OnInspectorGUI");
                data["createGUI"] = Method(editor, "CreateInspectorGUI");
            }

            // Read the type and useForChildren arguments without constructing user attributes.
            static Type FindCustomType<TAttribute, TBase>(Type target) where TAttribute : Attribute
            {
                Type inherited = null;
                int closest = int.MaxValue;
                foreach (var candidate in TypeCache.GetTypesWithAttribute<TAttribute>())
                {
                    if (candidate.IsAbstract || !typeof(TBase).IsAssignableFrom(candidate) ||
                        !ILGraph.IsUserType(candidate)) continue;
                    if (typeof(TBase) == typeof(Editor) && IsOdinHost(candidate)) continue;
                    foreach (var attr in candidate.CustomAttributes)
                    {
                        if (attr.AttributeType != typeof(TAttribute)) continue;
                        var args = attr.ConstructorArguments;
                        if (args.Count == 0 || !(args[0].Value is Type t)) continue;
                        int distance = 0;
                        for (var baseType = target; baseType != null; baseType = baseType.BaseType, distance++)
                        {
                            if (distance > 0 && !(args.Count > 1 && args[1].Value is bool children && children)) break;
                            if (baseType != t && !(baseType.IsGenericType && baseType.GetGenericTypeDefinition() == t)) continue;
                            if (distance == 0) return candidate;
                            if (distance < closest) { inherited = candidate; closest = distance; }
                            break;
                        }
                    }
                }
                return inherited;
            }

            int Drawer(Type type)
            {
                if (type == null) return -1;
                if (!propertyDrawers.TryGetValue(type, out var drawer))
                {
                    drawer = FindCustomType<CustomPropertyDrawer, PropertyDrawer>(type);
                    propertyDrawers[type] = drawer;
                }
                if (drawer == null) return -1;
                if (drawerIds.TryGetValue(drawer, out int id)) return id;
                graph.Register(drawer);
                drawerIds[drawer] = id = drawers.Count;
                drawers.Add(new JObject {
                    ["type"] = ILGraph.Name(drawer),
                    ["ctor"] = Constructor(drawer),
                    ["onGUI"] = Method(drawer, "OnGUI", typeof(Rect), typeof(SerializedProperty), typeof(GUIContent)),
                    ["createGUI"] = Method(drawer, "CreatePropertyGUI", typeof(SerializedProperty)),
                    ["height"] = Method(drawer, "GetPropertyHeight", typeof(SerializedProperty), typeof(GUIContent))
                });
                return id;
            }

            void Decorate(JObject prop, FieldInfo field)
            {
                if (field == null) return;
                var annotations = new JArray();
                foreach (var attr in field.CustomAttributes)
                {
                    if (attr.AttributeType == typeof(HideInInspector)) prop["hidden"] = true;
                    if (!typeof(PropertyAttribute).IsAssignableFrom(attr.AttributeType)) continue;
                    var args = attr.ConstructorArguments;
                    var annotation = new JObject {
                        ["type"] = ILGraph.Name(attr.AttributeType),
                        ["args"] = new JArray(args.Select(a => Format(a.Value))),
                        ["names"] = new JArray(attr.Constructor.GetParameters().Select(p => p.Name))
                    };
                    if (ILGraph.IsUserType(attr.AttributeType))
                    {
                        graph.Register(attr.AttributeType);
                        annotation["ctor"] = graph.Add(attr.Constructor);
                    }
                    annotations.Add(annotation);
                    if (attr.AttributeType == typeof(HeaderAttribute)) prop["header"] = Format(args[0].Value);
                    else if (attr.AttributeType == typeof(SpaceAttribute)) prop["space"] = args.Count == 0 ? 8 : Convert.ToSingle(args[0].Value);
                    else if (attr.AttributeType == typeof(TooltipAttribute)) prop["tooltip"] = Format(args[0].Value);
                    else if (attr.AttributeType == typeof(ColorUsageAttribute))
                    {
                        prop["showAlpha"] = args.Count == 0 || Convert.ToBoolean(args[0].Value);
                        prop["hdr"] = args.Count > 1 && Convert.ToBoolean(args[1].Value);
                    }
                    else if (attr.AttributeType == typeof(RangeAttribute))
                    {
                        prop["min"] = Format(args[0].Value);
                        prop["max"] = Format(args[1].Value);
                    }
                    else if (attr.AttributeType == typeof(MinAttribute)) prop["min"] = Format(args[0].Value);

                    int drawer = Drawer(attr.AttributeType);
                    if (drawer != -1 && (int)prop["drawer"] == -1)
                    {
                        prop["drawer"] = drawer;
                        prop["attribute"] = annotation;
                    }
                }
                if (annotations.Count != 0) prop["attributes"] = annotations;
            }
        }
    }
}
