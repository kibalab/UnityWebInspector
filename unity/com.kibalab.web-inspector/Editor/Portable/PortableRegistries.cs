using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Kiba.WebInspector.Portable
{
    public static partial class PortableExporter
    {
        sealed partial class Scene
        {
            // Follow one reverse link for registries: only literal, single-type
            // FindAssets queries in reachable methods can nominate a collection.
            static IEnumerable<string> Queries(ILGraph.Data data)
            {
                foreach (var method in data.methods)
                {
                    var code = method.code;
                    for (int i = 1; i < code.Length; ++i)
                    {
                        if (!code[i - 1].StartsWith("ldstr t:", StringComparison.Ordinal) ||
                            !code[i].StartsWith("call ", StringComparison.Ordinal) ||
                            !int.TryParse(code[i].Substring(5), out int index) || index < 0 || index >= data.methods.Length)
                            continue;
                        var call = data.methods[index];
                        if (call.owner != "UnityEditor.AssetDatabase" || call.name != "FindAssets" || call.args.Length != 1) continue;
                        string name = code[i - 1].Substring("ldstr t:".Length);
                        if (name.Length != 0 && name.All(c => char.IsLetterOrDigit(c) || c == '_'))
                            yield return name;
                    }
                }
            }

            IEnumerable<ScriptableObject> Registries(ILGraph.Data data)
            {
                foreach (string name in Queries(data).Distinct())
                {
                    // Never run an untyped or dynamically constructed search over a user's project.
                    if (!TypeCache.GetTypesDerivedFrom<ScriptableObject>().Any(t => t.Name == name && ILGraph.IsUserType(t)))
                        continue;
                    foreach (string guid in AssetDatabase.FindAssets("t:" + name))
                    {
                        string path = AssetDatabase.GUIDToAssetPath(guid);
                        var obj = AssetDatabase.LoadAssetAtPath<ScriptableObject>(path);
                        if (obj && obj.GetType().Name == name && !known.Contains(obj.GetInstanceID()) && ReferencesSelection(obj))
                            yield return obj;
                    }
                }
            }

            bool ReferencesSelection(ScriptableObject obj)
            {
                using var source = new SerializedObject(obj);
                using var p = source.GetIterator();
                bool descend = true;
                while (p.Next(descend))
                {
                    descend = p.propertyType == SerializedPropertyType.Generic;
                    if (p.propertyType != SerializedPropertyType.ObjectReference || p.name == "m_Script") continue;
                    if (known.Contains(p.objectReferenceInstanceIDValue)) return true;
                }
                return false;
            }
        }
    }
}
