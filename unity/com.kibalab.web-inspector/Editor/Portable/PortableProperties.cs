using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Kiba.WebInspector.Portable
{
    public static partial class PortableExporter
    {
        sealed partial class Scene
        {
            static string Format(object value)
            {
                if (value == null) return "";
                if (value is bool b) return b ? "true" : "false";
                if (value is float f) return f.ToString("R", CultureInfo.InvariantCulture);
                if (value is double d) return d.ToString("R", CultureInfo.InvariantCulture);
                return Convert.ToString(value, CultureInfo.InvariantCulture);
            }

            static string Components(params float[] numbers) => string.Join(",", numbers.Select(n => Format(n)));
            static string Vector(Vector4 v) => Components(v.x, v.y, v.z, v.w);
            static string ColorValue(Color c) => Components(c.r, c.g, c.b, c.a);

            static JObject Property(string name, string label, Type type, string kind, string value)
            {
                return new JObject {
                    ["name"] = name, ["label"] = label, ["type"] = ILGraph.Name(type),
                    ["kind"] = kind, ["value"] = value, ["children"] = new JArray(), ["options"] = new JArray(),
                    ["tooltip"] = "", ["header"] = "", ["min"] = "", ["max"] = "",
                    ["isArray"] = false, ["hidden"] = false, ["readOnly"] = false, ["drawer"] = -1
                };
            }

            static FieldInfo Field(Type owner, string name)
            {
                for (var current = owner; current != null; current = current.BaseType)
                {
                    var field = current.GetField(name, Instance | BindingFlags.DeclaredOnly);
                    if (field != null) return field;
                }
                return null;
            }

            // Built-in components have native fields without corresponding managed FieldInfo.
            static Type NativeType(SerializedProperty p)
            {
                if (p.name == "m_Script") return typeof(MonoScript);
                if (p.isArray && p.propertyType == SerializedPropertyType.Generic)
                {
                    Type element = p.arraySize == 0 ? typeof(Object) : NativeType(p.GetArrayElementAtIndex(0));
                    return element.MakeArrayType();
                }
                switch (p.propertyType)
                {
                    case SerializedPropertyType.ObjectReference:
                        if (p.objectReferenceValue) return p.objectReferenceValue.GetType();
                        return typeof(Object);
                    case SerializedPropertyType.Boolean: return typeof(bool);
                    case SerializedPropertyType.Integer:
                    case SerializedPropertyType.Enum:
                    case SerializedPropertyType.LayerMask: return typeof(int);
                    case SerializedPropertyType.Float: return typeof(float);
                    case SerializedPropertyType.String: return typeof(string);
                    case SerializedPropertyType.Color: return typeof(Color);
                    case SerializedPropertyType.Rect: return typeof(Rect);
                    case SerializedPropertyType.Vector2: return typeof(Vector2);
                    case SerializedPropertyType.Vector3: return typeof(Vector3);
                    case SerializedPropertyType.Vector4: return typeof(Vector4);
                    case SerializedPropertyType.Quaternion: return typeof(Quaternion);
                    case SerializedPropertyType.Vector2Int: return typeof(Vector2Int);
                    case SerializedPropertyType.Vector3Int: return typeof(Vector3Int);
                    case SerializedPropertyType.Bounds: return typeof(Bounds);
                    case SerializedPropertyType.AnimationCurve: return typeof(AnimationCurve);
                    default: return typeof(object);
                }
            }

            void ReadProperties(Object target, JArray fields)
            {
                using var source = new SerializedObject(target);
                using var it = source.GetIterator();
                if (!it.Next(true)) return;
                do
                {
                    // Unity's ownership and prefab bookkeeping is encoded by Entity instead.
                    switch (it.name)
                    {
                        case "m_ObjectHideFlags": case "m_CorrespondingSourceObject": case "m_PrefabInstance":
                        case "m_PrefabAsset": case "m_GameObject": case "m_EditorHideFlags": case "m_EditorClassIdentifier":
                        case "m_Name": case "m_Father": case "m_Children": case "m_RootOrder": continue;
                    }
                    var field = Field(target.GetType(), it.name);
                    var data = Read(it, field, field?.FieldType ?? NativeType(it));
                    if (it.name == "m_Script") data["readOnly"] = true;
                    if (it.name == "m_Enabled") data["hidden"] = true;
                    fields.Add(data);
                } while (it.Next(false));
            }

            JObject Read(SerializedProperty p, FieldInfo field, Type type)
            {
                Type declared = type;
                bool array = p.isArray && p.propertyType == SerializedPropertyType.Generic;
                if (p.propertyType == SerializedPropertyType.ManagedReference && p.managedReferenceValue != null)
                    type = p.managedReferenceValue.GetType();
                if (ILGraph.IsUserType(type)) graph.Register(type);
                var prop = Property(p.name, p.displayName, type, p.propertyType.ToString(), Value(p));
                prop["path"] = p.propertyPath;
                prop["tooltip"] = p.tooltip ?? "";
                prop["isArray"] = array;
                prop["readOnly"] = !p.editable;
                Decorate(prop, field);
                if (!registryOnly && field != null) DescribeSlot(prop, declared, field.IsDefined(typeof(SerializeReference), true), field);
                else if (!registryOnly && p.propertyType == SerializedPropertyType.ManagedReference)
                    DescribeSlot(prop, declared, true, null);
                if (!array && (int)prop["drawer"] == -1) prop["drawer"] = Drawer(type);

                var children = (JArray)prop["children"];
                if (array)
                {
                    Type element = type.IsArray ? type.GetElementType() :
                        type.IsGenericType ? type.GetGenericArguments()[0] : null;
                    prop["size"] = p.arraySize;
                    for (int i = 0; i < p.arraySize; ++i)
                    {
                        using var child = p.GetArrayElementAtIndex(i);
                        var item = Read(child, null, element ?? NativeType(child));
                        item["name"] = "data[" + i + "]";
                        children.Add(item);
                    }
                }
                else if (p.propertyType == SerializedPropertyType.Generic || p.propertyType == SerializedPropertyType.ManagedReference)
                {
                    if (p.propertyType == SerializedPropertyType.ManagedReference)
                    {
                        long id = p.managedReferenceId;
                        prop["managedReferenceId"] = Format(id);
                        if (id < 0 || !activeReferences.Add(id)) return prop;
                    }
                    using var child = p.Copy();
                    if (child.Next(true)) do
                    {
                        if (child.depth <= p.depth) break;
                        var member = Field(type, child.name);
                        children.Add(Read(child, member, member?.FieldType ?? NativeType(child)));
                    } while (child.Next(false));
                    if (p.propertyType == SerializedPropertyType.ManagedReference)
                        activeReferences.Remove(p.managedReferenceId);
                }
                else if (p.propertyType == SerializedPropertyType.Enum)
                {
                    prop["options"] = new JArray(p.enumDisplayNames);
                    prop["enumNames"] = new JArray(p.enumNames);
                    prop["optionValues"] = new JArray(p.enumNames.Select((n,i) =>
                        Format(type.GetField(n, BindingFlags.Static | BindingFlags.Public)?.GetRawConstantValue() ?? i)));
                    prop["rawValue"] = Format(p.intValue);
                    prop["flags"] = type.IsDefined(typeof(FlagsAttribute), false);
                }
                return prop;
            }

            readonly HashSet<long> activeReferences = new HashSet<long>();

            string Value(SerializedProperty p)
            {
                switch (p.propertyType)
                {
                    case SerializedPropertyType.Boolean: return Format(p.boolValue);
                    case SerializedPropertyType.Character:
                    case SerializedPropertyType.LayerMask:
                    case SerializedPropertyType.Integer: return Format(p.longValue);
                    case SerializedPropertyType.Enum: return Format(p.enumValueIndex);
                    case SerializedPropertyType.Float: return p.type == "double" ? Format(p.doubleValue) : Format(p.floatValue);
                    case SerializedPropertyType.String: return p.stringValue;
                    case SerializedPropertyType.ObjectReference: return Format(Reference(p.objectReferenceValue));
                    case SerializedPropertyType.ExposedReference: return Format(Reference(p.exposedReferenceValue));
                    case SerializedPropertyType.Color: return ColorValue(p.colorValue);
                    case SerializedPropertyType.Vector2:
                        var v2 = p.vector2Value; return Components(v2.x,v2.y);
                    case SerializedPropertyType.Vector3:
                        var v3 = p.vector3Value; return Components(v3.x,v3.y,v3.z);
                    case SerializedPropertyType.Vector4: return Vector(p.vector4Value);
                    case SerializedPropertyType.Quaternion:
                        var q = p.quaternionValue; return Components(q.x,q.y,q.z,q.w);
                    case SerializedPropertyType.Rect:
                        var rect = p.rectValue; return Components(rect.x,rect.y,rect.width,rect.height);
                    case SerializedPropertyType.Vector2Int:
                        var i2 = p.vector2IntValue; return string.Join(",", i2.x, i2.y);
                    case SerializedPropertyType.Vector3Int:
                        var i3 = p.vector3IntValue; return string.Join(",", i3.x, i3.y, i3.z);
                    case SerializedPropertyType.Bounds:
                        var b = p.boundsValue; return Components(b.center.x,b.center.y,b.center.z,b.size.x,b.size.y,b.size.z);
                    case SerializedPropertyType.AnimationCurve: return JsonUtility.ToJson(p.animationCurveValue);
                    case SerializedPropertyType.Generic:
                    case SerializedPropertyType.ManagedReference: return "";
                    default:
                        warnings.Add("Unsupported serialized value " + p.propertyPath + " (" + p.propertyType + ")");
                        return "";
                }
            }

            void ReadMaterial(Material material, JArray fields, JObject data)
            {
                var shader = material.shader;
                AddShaderEditor(material, data);
                for (int i = 0; i < shader.GetPropertyCount(); ++i)
                {
                    string name = shader.GetPropertyName(i);
                    string label = shader.GetPropertyDescription(i);
                    JObject prop;
                    switch (shader.GetPropertyType(i))
                    {
                        case ShaderPropertyType.Color:
                            prop = Property(name, label, typeof(Color), "Color", ColorValue(material.GetColor(name))); break;
                        case ShaderPropertyType.Vector:
                            prop = Property(name, label, typeof(Vector4), "Vector4", Vector(material.GetVector(name))); break;
                        case ShaderPropertyType.Texture:
                            prop = Property(name, label, typeof(Texture), "ObjectReference", Format(Reference(material.GetTexture(name)))); break;
                        case ShaderPropertyType.Int:
                            prop = Property(name, label, typeof(int), "Integer", Format(material.GetInteger(name))); break;
                        default:
                            prop = Property(name, label, typeof(float), "Float", Format(material.GetFloat(name)));
                            if (shader.GetPropertyType(i) == ShaderPropertyType.Range)
                            {
                                var range = shader.GetPropertyRangeLimits(i);
                                prop["min"] = Format(range.x);
                                prop["max"] = Format(range.y);
                            }
                            break;
                    }
                    prop["shaderIndex"] = i;
                    prop["shaderType"] = shader.GetPropertyType(i).ToString();
                    prop["shaderFlags"] = (int)shader.GetPropertyFlags(i);
                    prop["attributes"] = new JArray(shader.GetPropertyAttributes(i));
                    prop["hidden"] = (shader.GetPropertyFlags(i) & ShaderPropertyFlags.HideInInspector) != 0;
                    if (shader.GetPropertyType(i) == ShaderPropertyType.Texture)
                    {
                        var tiling = material.GetTextureScale(name);
                        var offset = material.GetTextureOffset(name);
                        if (!(bool)prop["hidden"] && material.GetTexture(name) is Texture2D map)
                        {
                            var id = Format(map.GetInstanceID());
                            if (textureIcons[id] == null && known.Contains(map.GetInstanceID()))
                                textureIcons[id] = MaterialThumbnail.MapIcon(map);
                        }
                        prop["dimension"] = (int)shader.GetPropertyTextureDimension(i);
                        prop["scaleOffset"] = new JArray(tiling.x, tiling.y, offset.x, offset.y);
                    }
                    AddShaderDrawers(shader, i, prop);
                    fields.Add(prop);
                }
            }
        }
    }
}
