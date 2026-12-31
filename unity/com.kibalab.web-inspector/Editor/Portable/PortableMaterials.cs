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
            // Resolve the same editor as MaterialEditor without constructing it.
            // An export must never run a project's ShaderGUI, change keywords or dirty assets.
            const BindingFlags ShaderStatic = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
            static readonly MethodInfo ResolveShaderEditor = typeof(Editor).Assembly
                .GetType("UnityEditor.ShaderGUIUtility")?.GetMethod("ExtractCustomEditorType", ShaderStatic,
                    null, new[] {typeof(string)}, null);
            static readonly MethodInfo SupportsInstancing = typeof(ShaderUtil)
                .GetMethod("HasInstancing", ShaderStatic, null, new[] {typeof(Shader)}, null);
            static readonly PropertyInfo RawQueue = typeof(Material).GetProperty("rawRenderQueue", Instance);

            int ShaderMethod(Type type, string name, params Type[] signature)
            {
                for (var t = type; t != null && t != typeof(ShaderGUI) && t != typeof(MaterialPropertyDrawer); t = t.BaseType)
                {
                    var m = t.GetMethod(name, Instance | BindingFlags.DeclaredOnly, null, signature, null);
                    if (m != null) return graph.Add(m);
                }
                return -1;
            }

            void AddShaderEditor(Material material, JObject entity)
            {
                var shader = material.shader;
                entity["expanded"] = UnityEditorInternal.InternalEditorUtility.GetIsInspectorExpanded(material);
                string name = ShaderUtil.GetCurrentCustomEditor(shader) ?? "";
                var state = new JObject {
                    ["customEditor"] = name, ["type"] = "", ["ctor"] = -1, ["onGUI"] = -1, ["validate"] = -1,
                    ["queue"] = RawQueue != null ? (int)RawQueue.GetValue(material) : material.renderQueue,
                    ["defaultQueue"] = shader.renderQueue, ["keywords"] = new JArray(material.shaderKeywords),
                    ["instancing"] = material.enableInstancing,
                    ["supportsInstancing"] = SupportsInstancing != null && (bool)SupportsInstancing.Invoke(null, new object[]{ shader }),
                    ["doubleSidedGI"] = material.doubleSidedGI, ["giFlags"] = (int)material.globalIlluminationFlags,
                    ["renderType"] = material.GetTag("RenderType", false, ""),
                    ["shaderGraph"] = AssetDatabase.GetAssetPath(shader).EndsWith(".shadergraph", StringComparison.OrdinalIgnoreCase),
                    ["passes"] = new JArray(Enumerable.Range(0, material.passCount).Select(i => material.GetPassName(i)))
                };
                entity["material"] = state;
                string areaKey = "CoreRP:Material:UI_State:" + shader.name;
                if (EditorPrefs.HasKey(areaKey)) state["expandedAreas"] = EditorPrefs.GetInt(areaKey);
                var passEnabled = new JObject();
                foreach (string pass in (JArray)state["passes"])
                    if (!string.IsNullOrEmpty(pass)) passEnabled[pass] = material.GetShaderPassEnabled(pass);
                state["passEnabled"] = passEnabled;
                var icon = MaterialThumbnail.Read(material);
                if (!string.IsNullOrEmpty(icon)) state["thumbnail"] = icon;
                if (string.IsNullOrEmpty(name)) return;
                Type type = ResolveShaderEditor?.Invoke(null, new object[] { name }) as Type;
                if (type == null) type = TypeCache.GetTypesDerivedFrom<ShaderGUI>()
                    .FirstOrDefault(t => t.FullName == name || t.FullName == "UnityEditor." + name);
                if (type == null || !typeof(ShaderGUI).IsAssignableFrom(type) || type.IsAbstract)
                {
                    state["unsupported"] = name;
                    return;
                }
                // Query the installed render pipeline's shader classification and
                // build settings. Only call the pipeline's own read-only APIs.
                if (type.Assembly.GetName().Name == "Unity.RenderPipelines.Universal.Editor")
                {
                    var api = type.Assembly.GetType("Unity.Rendering.Universal.ShaderUtils");
                    var getId = api?.GetMethod("GetShaderID", ShaderStatic, null, new[]{typeof(Shader)}, null);
                    try
                    {
                        var shaderId = getId?.Invoke(null, new object[]{shader});
                        if (shaderId != null)
                        {
                            state["shaderId"] = Convert.ToInt32(shaderId);
                            state["hasMotionVectors"] = (bool?)api.GetMethod("HasMotionVectorLightModeTag", ShaderStatic)
                                ?.Invoke(null, new[]{shaderId}) ?? false;
                            state["spacewarp"] = (bool?)api.GetMethod("IsSpacewarpSupported", ShaderStatic)?.Invoke(null,null) ?? false;
                        }
                    }
                    catch (TargetInvocationException) { /* Optional in other pipeline versions. */ }
                }
                graph.RegisterShaderEditor(type);
                state["type"] = ILGraph.Name(type);
                state["ctor"] = Constructor(type);
                state["onGUI"] = ShaderMethod(type, "OnGUI", typeof(MaterialEditor), typeof(MaterialProperty[]));
                state["validate"] = ShaderMethod(type, "ValidateMaterial", typeof(Material));
            }

            readonly Dictionary<string, Type> shaderDrawers = new Dictionary<string, Type>();
            void AddShaderDrawers(Shader shader, int index, JObject field)
            {
                foreach (string raw in (JArray)field["attributes"])
                {
                    var bracket = raw.IndexOf('(');
                    string name = bracket < 0 ? raw.Trim() : raw.Substring(0, bracket).Trim();
                    string argsText = bracket < 0 ? "" : raw.Substring(bracket + 1).TrimEnd(')').Trim();
                    string[] args = argsText == "" ? Array.Empty<string>() : argsText.Split(',').Select(s => s.Trim()).ToArray();
                    if (name == "Enum" && args.Length == 1)
                    {
                        // A ShaderLab Enum accepts a fully qualified CLR type as well as pairs of names and values.
                        Type enumType = AppDomain.CurrentDomain.GetAssemblies()
                            .Select(a => a.GetType(args[0], false)).FirstOrDefault(t => t != null && t.IsEnum);
                        if (enumType == null && !args[0].Contains("."))
                            enumType = TypeCache.GetTypesDerivedFrom<Enum>().FirstOrDefault(t => t.Name == args[0]);
                        if (enumType != null)
                        {
                            field["enumNames"] = new JArray(Enum.GetNames(enumType));
                            field["enumValues"] = new JArray(Enum.GetValues(enumType).Cast<object>().Select(Convert.ToDouble));
                        }
                        continue;
                    }
                    if (!shaderDrawers.TryGetValue(name, out var type))
                    {
                        var aliases = new[] { name, name+"Drawer", "Material"+name+"Drawer", name+"Decorator", "Material"+name+"Decorator" };
                        type = TypeCache.GetTypesDerivedFrom<MaterialPropertyDrawer>().FirstOrDefault(t => aliases.Contains(t.Name));
                        shaderDrawers[name] = type;
                    }
                    if (type == null || !ILGraph.IsUserType(type)) continue;
                    var ctor = type.GetConstructors(Instance).FirstOrDefault(c => c.GetParameters().Length == args.Length &&
                        c.GetParameters().All(p => p.ParameterType == typeof(string) || p.ParameterType == typeof(float)));
                    if (ctor == null) continue;
                    graph.RegisterShaderEditor(type);
                    var item = new JObject {
                        ["type"] = ILGraph.Name(type), ["attribute"] = raw, ["args"] = new JArray(args),
                        ["decorator"] = type.Name.EndsWith("Decorator", StringComparison.Ordinal),
                        ["ctor"] = graph.Add(ctor),
                        ["onGUI"] = ShaderMethod(type, "OnGUI", typeof(Rect), typeof(MaterialProperty), typeof(GUIContent), typeof(MaterialEditor)),
                        ["onString"] = ShaderMethod(type, "OnGUI", typeof(Rect), typeof(MaterialProperty), typeof(string), typeof(MaterialEditor))
                    };
                    if (field["materialDrawers"] == null) field["materialDrawers"] = new JArray();
                    ((JArray)field["materialDrawers"]).Add(item);
                }
            }
        }
    }
}
