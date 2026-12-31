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
            // Odin generates editor subclasses for ordinary behaviours. Keep explicit
            // project overrides, but never register the generated host as an editor.
            static bool IsOdinHost(Type editor)
            {
                for (var t = editor; t != null; t = t.BaseType)
                {
                    if (t.FullName != "Sirenix.OdinInspector.Editor.OdinEditor") continue;
                    return editor == t || editor.Assembly.IsDynamic || !ILGraph.IsUserType(editor) ||
                        editor.GetMethod("OnInspectorGUI", Instance | BindingFlags.DeclaredOnly, null, Type.EmptyTypes, null) == null &&
                        editor.GetMethod("CreateInspectorGUI", Instance | BindingFlags.DeclaredOnly, null, Type.EmptyTypes, null) == null;
                }
                return false;
            }

            void AddAttributeInspector(Type type, JObject data)
            {
                var chain = new Stack<Type>();
                for (var t = type; ILGraph.IsUserType(t); t = t.BaseType) chain.Push(t);
                var fields = new JArray();
                var buttons = new JArray();
                bool decorated = false;
                foreach (var owner in chain)
                {
                    foreach (var field in owner.GetFields(Instance | BindingFlags.DeclaredOnly).OrderBy(f => f.MetadataToken))
                    {
                        if (field.IsInitOnly || field.IsNotSerialized || field.IsDefined(typeof(HideInInspector), false) ||
                            !field.IsPublic && !field.IsDefined(typeof(SerializeField), false) &&
                            !field.IsDefined(typeof(SerializeReference), false)) continue;
                        var item = new JObject { ["name"] = field.Name };
                        ReadAttributes(type, field, item);
                        decorated |= item.Count > 1;
                        fields.Add(item);
                    }
                    foreach (var method in owner.GetMethods(Instance | BindingFlags.DeclaredOnly).OrderBy(m => m.MetadataToken))
                    {
                        if (method.IsSpecialName || method.IsAbstract || method.ContainsGenericParameters ||
                            method.ReturnType != typeof(void) || method.GetParameters().Length != 0) continue;
                        var item = new JObject();
                        ReadAttributes(type, method, item);
                        if (item["label"] == null) continue;
                        item["method"] = graph.Add(method);
                        buttons.Add(item);
                    }
                }
                if (decorated || buttons.Count > 0)
                    data["inspector"] = new JObject { ["fields"] = fields, ["buttons"] = buttons };
            }

            static bool Number(CustomAttributeTypedArgument arg) =>
                arg.Value is double d && !double.IsNaN(d) && !double.IsInfinity(d) ||
                arg.Value is float f && !float.IsNaN(f) && !float.IsInfinity(f);

            // Decode only literal arguments. Never instantiate attributes or evaluate
            // expressions from the project while exporting its inspector.
            static void ReadAttributes(Type type, MemberInfo member, JObject item)
            {
                foreach (var attr in CustomAttributeData.GetCustomAttributes(member))
                {
                    if (attr.AttributeType.Namespace != "Sirenix.OdinInspector") continue;
                    var args = attr.ConstructorArguments;
                    string text = args.Count > 0 ? args[0].Value as string : null;
                    string name = attr.AttributeType.Name;
                    switch (name)
                    {
                        case "TabGroupAttribute":
                            string tab = args.Count > 1 && args[1].Value is string child ? child : text;
                            if (!string.IsNullOrEmpty(tab)) item["tab"] = tab;
                            break;
                        case "BoxGroupAttribute":
                            if (!string.IsNullOrEmpty(text)) item["box"] = text;
                            break;
                        case "ShowIfAttribute":
                        case "HideIfAttribute":
                        case "DisableIfAttribute":
                        case "EnableIfAttribute":
                            if (string.IsNullOrEmpty(text) || Field(type, text)?.FieldType != typeof(bool) ||
                                args.Count > 1 && args[1].ArgumentType != typeof(bool)) break;
                            string key = name.Substring(0, name.Length - "Attribute".Length);
                            item[char.ToLowerInvariant(key[0]) + key.Substring(1)] = text;
                            break;
                        case "LabelTextAttribute" when member is FieldInfo:
                            if (text != null) item["label"] = text;
                            break;
                        case "ReadOnlyAttribute" when member is FieldInfo:
                            item["readOnly"] = true;
                            break;
                        case "PropertyRangeAttribute" when args.Count == 2 && args.All(Number):
                            item["min"] = Convert.ToDouble(args[0].Value);
                            item["max"] = Convert.ToDouble(args[1].Value);
                            break;
                        case "ProgressBarAttribute" when args.Count == 5 && args.All(Number):
                            item["progress"] = new JObject {
                                ["min"] = Convert.ToDouble(args[0].Value), ["max"] = Convert.ToDouble(args[1].Value),
                                ["color"] = new JArray(args.Skip(2).Select(a => Convert.ToSingle(a.Value)))
                            };
                            break;
                        case "ButtonAttribute" when member is MethodInfo:
                            item["label"] = string.IsNullOrEmpty(text) ? ObjectNames.NicifyVariableName(member.Name) : text;
                            break;
                    }
                }
            }
        }
    }
}
