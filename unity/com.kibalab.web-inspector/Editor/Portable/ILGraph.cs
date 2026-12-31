using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Kiba.WebInspector.Portable
{
    // Only export managed code reachable from the selected inspectors' entry points.
    // Reading metadata never initializes, constructs or invokes user types.
    public sealed class ILGraph
    {
        [Serializable]
        public sealed class Data
        {
            public Method[] methods;
            public Field[] fields;
            public TypeInfo[] types;
            public string[] diagnostics;
        }

        [Serializable]
        public sealed class Method
        {
            public string owner, name, returns;
            public string[] args, generics, locals, code;
            public bool hasThis, isPublic, isPrivate;
            public Handler[] handlers;
            public Override[] overrides;
        }

        [Serializable]
        public sealed class Handler
        {
            // Ranges are half-open, and all destinations are instruction indices.
            public string kind, type;
            public int start, end, handler, handlerEnd, filter = -1;
        }

        [Serializable]
        public sealed class Override
        {
            public string type;
            public int method;
        }

        [Serializable]
        public sealed class Field
        {
            public string owner, name, type, data;
            public bool isStatic, isPublic, isPrivate;
            public AttributeInfo[] attributes;
        }

        [Serializable]
        public sealed class AttributeInfo
        {
            public string type;
            public int constructorId;
            public AttributeArg[] fields;
        }

        [Serializable]
        public sealed class AttributeArg
        {
            public string name, type, value;
            public bool named, isNull;
            public string[] values;
        }

        [Serializable]
        public sealed class TypeInfo
        {
            public string name, parent;
            public string[] interfaces;
            public bool valueType, isEnum;
            public string[] enumNames, enumValues;
            public bool helpURL;
            public int cctor = -1;
            public int[] fields;
        }

        const BindingFlags Declared = BindingFlags.Instance | BindingFlags.Static |
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

        readonly Dictionary<MethodBase, int> methodIds = new Dictionary<MethodBase, int>();
        readonly Dictionary<FieldInfo, int> fieldIds = new Dictionary<FieldInfo, int>();
        readonly HashSet<Type> seenTypes = new HashSet<Type>();
        readonly List<Type> types = new List<Type>();
        readonly List<MethodBase> methods = new List<MethodBase>();
        readonly List<Field> fields = new List<Field>();
        readonly List<string> diagnostics = new List<string>();
        readonly HashSet<Type> seenConcrete = new HashSet<Type>();
        readonly List<Type> concrete = new List<Type>();
        readonly List<int> slots = new List<int>();
        readonly Dictionary<int, List<Override>> dispatch = new Dictionary<int, List<Override>>();
        static readonly Dictionary<ushort, OpCode> opcodes = ReadOpcodes();

        public static string Name(Type type)
        {
            if (type == null) return "";
            if (type.IsByRef) return Name(type.GetElementType()) + "&";
            if (type.IsPointer) return Name(type.GetElementType()) + "*";
            if (type.IsArray) return Name(type.GetElementType()) + "[" + new string(',', type.GetArrayRank() - 1) + "]";
            if (type.IsGenericParameter) return (type.DeclaringMethod == null ? "!" : "!!") + type.GenericParameterPosition;
            if (!type.IsGenericType) return type.FullName ?? type.Name;
            var definition = type.GetGenericTypeDefinition();
            return (definition.FullName ?? definition.Name) + "[" + string.Join(",", Array.ConvertAll(type.GetGenericArguments(), Name)) + "]";
        }

        public static bool IsUserType(Type type)
        {
            if (type == null || type.IsGenericParameter || type.HasElementType) return false;
            string assembly = type.Assembly.GetName().Name;
            if (assembly.StartsWith("Sirenix.", StringComparison.Ordinal)) return false;
            return !(assembly == "mscorlib" || assembly == "netstandard" || assembly == "System" ||
                assembly == "UnityEditor" || assembly == "UnityEngine" || assembly == "Microsoft.CSharp" ||
                assembly.StartsWith("System.", StringComparison.Ordinal) ||
                assembly.StartsWith("Mono.", StringComparison.Ordinal) ||
                assembly.StartsWith("Unity.", StringComparison.Ordinal) ||
                assembly.StartsWith("UnityEngine.", StringComparison.Ordinal) ||
                assembly.StartsWith("UnityEditor.", StringComparison.Ordinal) ||
                assembly.StartsWith("Microsoft.Win32.", StringComparison.Ordinal));
        }

        // Only the selected shader editor and its nested helpers are managed
        // entry points. Engine and editor services remain host API calls.
        readonly HashSet<Type> shaderEditors = new HashSet<Type>();

        public void RegisterShaderEditor(Type editor)
        {
            for (var t = editor; t != null && t.FullName != "UnityEditor.ShaderGUI" &&
                t.FullName != "UnityEditor.MaterialPropertyDrawer" && t != typeof(object); t = t.BaseType)
                shaderEditors.Add(t);
            Register(editor);
        }

        bool IsManaged(Type type)
        {
            if (IsUserType(type)) return true;
            if (type == null || type.HasElementType || type.IsGenericParameter) return false;
            for (var t = type; t != null; t = t.DeclaringType)
                if (shaderEditors.Contains(t)) return true;
            // Render-pipeline packages split the implementation into sibling
            // helper types. Include reachable methods in that editor namespace
            // without traversing unrelated engine or pipeline assemblies.
            if (type.Namespace != null && type.Namespace.EndsWith(".ShaderGUI", StringComparison.Ordinal))
                foreach (var e in shaderEditors)
                    if (e.Assembly == type.Assembly && e.Namespace == type.Namespace) return true;
            return false;
        }

        public void Register(Type type)
        {
            Track(type);
            if (IsManaged(type) && !type.IsAbstract && !type.ContainsGenericParameters && seenConcrete.Add(type))
                concrete.Add(type);
        }

        void Track(Type type)
        {
            if (type == null || type.IsGenericParameter || !seenTypes.Add(type)) return;
            if (type.HasElementType) { Track(type.GetElementType()); return; }
            if (type.IsGenericType)
                foreach (var parameter in type.GetGenericArguments()) Track(parameter);
            if (type.Assembly == typeof(string).Assembly && type.IsPrimitive) return;
            if (types.Count >= 16384) throw new InvalidOperationException("Inspector graph contains too many types.");
            types.Add(type);
        }

        public int Add(MethodBase method)
        {
            if (method == null) return -1;
            int id;
            if (methodIds.TryGetValue(method, out id)) return id;
            if (methods.Count >= 32768) throw new InvalidOperationException("Inspector graph contains too many methods.");
            id = methods.Count;
            methods.Add(method);
            methodIds.Add(method, id);
            return id;
        }

        int Slot(MethodBase method)
        {
            int index = Add(method);
            if (method.IsVirtual && !method.IsFinal && !dispatch.ContainsKey(index))
            {
                slots.Add(index);
                dispatch[index] = new List<Override>();
            }
            return index;
        }

        int AddField(FieldInfo field)
        {
            int index;
            if (fieldIds.TryGetValue(field, out index)) return index;
            Track(field.DeclaringType);
            Track(field.FieldType);
            index = fields.Count;
            fieldIds.Add(field, index);
            var info = new Field {
                owner = Name(field.DeclaringType), name = field.Name, type = Name(field.FieldType),
                isStatic = field.IsStatic, isPublic = field.IsPublic, isPrivate = field.IsPrivate, data = ""
            };
            fields.Add(info);
            info.attributes = IsUserType(field.DeclaringType) ? Attributes(field) : Array.Empty<AttributeInfo>();
            if ((field.Attributes & FieldAttributes.HasFieldRVA) != 0 && IsUserType(field.DeclaringType))
            {
                try
                {
                    // Compiler-generated inline literal blobs (RuntimeHelpers.InitializeArray).
                    int size = Marshal.SizeOf(field.FieldType);
                    if (size < 1 || size > 16 * 1024 * 1024) throw new InvalidDataException("Invalid RVA size " + size);
                    var bytes = new byte[size];
                    RuntimeHelpers.InitializeArray(bytes, field.FieldHandle);
                    info.data = Convert.ToBase64String(bytes);
                }
                catch (Exception error) { Diagnostic(info.owner + "." + info.name, error); }
            }
            return index;
        }

        // CustomAttributeData reads the blob without executing an attribute constructor.
        // Parameter order is retained so the VM can instantiate user attributes lazily.
        AttributeInfo[] Attributes(FieldInfo field)
        {
            var result = new List<AttributeInfo>();
            try
            {
                foreach (var attr in CustomAttributeData.GetCustomAttributes(field))
                {
                    // Declarative inspector settings are exported separately, without plugin code.
                    if (attr.AttributeType.Assembly.GetName().Name.StartsWith("Sirenix.", StringComparison.Ordinal)) continue;
                    var args = new List<AttributeArg>();
                    var parameters = attr.Constructor.GetParameters();
                    for (int i = 0; i < attr.ConstructorArguments.Count; ++i)
                        args.Add(AttributeParameter(parameters[i].Name ?? "arg" + i, attr.ConstructorArguments[i], false));
                    foreach (var arg in attr.NamedArguments)
                    {
                        args.Add(AttributeParameter(arg.MemberName, arg.TypedValue, true));
                        if (IsUserType(attr.AttributeType) && arg.MemberInfo is PropertyInfo prop)
                            Add(prop.GetSetMethod(true));
                    }
                    result.Add(new AttributeInfo {
                        type = Name(attr.AttributeType),
                        constructorId = IsUserType(attr.AttributeType) ? Add(attr.Constructor) : -1,
                        fields = args.ToArray()
                    });
                }
            }
            catch (Exception error) { Diagnostic(Name(field.DeclaringType) + "." + field.Name + " attributes", error); }
            return result.ToArray();
        }

        static AttributeArg AttributeParameter(string name, CustomAttributeTypedArgument arg, bool named)
        {
            var result = new AttributeArg {
                name = name, type = Name(arg.ArgumentType), value = "", named = named, isNull = arg.Value == null,
                values = Array.Empty<string>()
            };
            if (arg.Value is IList<CustomAttributeTypedArgument> elements)
            {
                var items = new string[elements.Count];
                for (int i = 0; i < items.Length; ++i) items[i] = AttributeText(elements[i].Value);
                result.values = items;
            }
            else result.value = AttributeText(arg.Value);
            return result;
        }

        static string AttributeText(object value)
        {
            if (value is Type t) return Name(t);
            if (value is bool b) return b ? "true" : "false";
            return Convert.ToString(value, CultureInfo.InvariantCulture);
        }

        // External consumers such as Enumerable.ToArray call these methods even
        // when there is no explicit callvirt to the iterator in the input IL.
        void IteratorSlots(Type type)
        {
            foreach (var iface in type.GetInterfaces())
            {
                var key = iface.IsGenericType ? iface.GetGenericTypeDefinition() : iface;
                if (key == typeof(IEnumerable<>) || key == typeof(IEnumerator<>) ||
                    key == typeof(System.Collections.IEnumerable) || key == typeof(System.Collections.IEnumerator) ||
                    key == typeof(System.Runtime.CompilerServices.IAsyncStateMachine) ||
                    (key == typeof(IDisposable) && typeof(System.Collections.IEnumerator).IsAssignableFrom(type)))
                    foreach (var m in iface.GetMethods(Declared)) Slot(m);
            }
        }

        TypeInfo Describe(Type type)
        {
            var info = new TypeInfo {
                name = Name(type), parent = Name(type.BaseType),
                valueType = type.IsValueType, isEnum = type.IsEnum, fields = Array.Empty<int>(),
                interfaces = Array.ConvertAll(type.GetInterfaces(), Name),
                enumNames = Array.Empty<string>(), enumValues = Array.Empty<string>()
            };
            Track(type.BaseType);
            bool user = IsManaged(type);
            if (type.IsEnum && (user || shaderEditors.Count != 0))
            {
                if (shaderEditors.Count > 0)
                    foreach (var attr in type.GetCustomAttributesData())
                        if (attr.AttributeType.Name.EndsWith("HelpURLAttribute", StringComparison.Ordinal) ||
                            attr.AttributeType.Name.EndsWith("HelpURL", StringComparison.Ordinal)) info.helpURL = true;
                info.enumNames = Enum.GetNames(type);
                info.enumValues = Array.ConvertAll(info.enumNames,
                    n => Convert.ToString(type.GetField(n, Declared).GetRawConstantValue(), CultureInfo.InvariantCulture));
            }
            // Pull the cctor for package property-name tables as IL too.
            // Reading their fields via reflection would run the code in Unity.
            if (!user && type.TypeInitializer != null)
            {
                foreach (var editor in shaderEditors)
                    if (editor.Assembly == type.Assembly && editor.Namespace == type.Namespace + ".ShaderGUI" &&
                        Array.Exists(type.GetFields(Declared), f => f.IsStatic && f.IsInitOnly &&
                            (f.FieldType == typeof(string) || f.FieldType.FullName == "UnityEngine.GUIContent")))
                    {
                        user = true;
                        break;
                    }
                if (user) shaderEditors.Add(type);
            }
            if (user && !type.ContainsGenericParameters)
            {
                info.cctor = Add(type.TypeInitializer);
                if (!type.IsAbstract) IteratorSlots(type);
            }
            bool engineStruct = type.IsValueType && type.Namespace == "UnityEngine" && !type.IsEnum;
            if ((user || engineStruct) && !type.ContainsGenericParameters)
            {
                var members = new List<int>();
                foreach (var field in type.GetFields(Declared))
                {
                    if (field.IsStatic || field.IsLiteral || (engineStruct && !field.IsPublic)) continue;
                    members.Add(AddField(field));
                }
                info.fields = members.ToArray();
            }
            return info;
        }

        // Reflection calls often use nameof/member-name constants. Retain only
        // matching members of concrete exported or explicitly referenced types.
        // No arbitrary assembly scan or invocation is performed at export time.
        readonly HashSet<string> memberNames = new HashSet<string>(StringComparer.Ordinal);
        readonly HashSet<Type> literalTypes = new HashSet<Type>();
        readonly HashSet<MethodBase> indirect = new HashSet<MethodBase>();
        bool reflectsMethods, reflectsProperties, reflectsConstructors, limitReported;

        void KeepIndirect(MethodBase method)
        {
            if (method == null || method.ContainsGenericParameters || methodIds.ContainsKey(method)) return;
            if (indirect.Count >= 512)
            {
                if (!limitReported) diagnostics.Add("Reached the 512-member limit for indirect reflection calls.");
                limitReported = true;
                return;
            }
            indirect.Add(method);
            Slot(method);
        }

        void LinkReflected()
        {
            if (!reflectsMethods && !reflectsProperties && !reflectsConstructors) return;
            foreach (var type in types)
            {
                if ((!seenConcrete.Contains(type) && !literalTypes.Contains(type)) || !IsUserType(type) || type.ContainsGenericParameters)
                    continue;
                if (reflectsConstructors && literalTypes.Contains(type))
                    KeepIndirect(type.GetConstructor(Type.EmptyTypes));
                for (Type current = type; IsUserType(current); current = current.BaseType)
                {
                    if (reflectsMethods)
                        foreach (var method in current.GetMethods(Declared))
                            if (memberNames.Contains(method.Name)) KeepIndirect(method);
                    if (reflectsProperties)
                        foreach (var prop in current.GetProperties(Declared))
                            if (memberNames.Contains(prop.Name))
                            {
                                KeepIndirect(prop.GetGetMethod(true));
                                KeepIndirect(prop.GetSetMethod(true));
                            }
                }
            }
        }

        // Newobj can introduce new concrete targets; an implementation can introduce
        // previously unseen virtual calls. Resolve both sets until the graph closes.
        public Data Build()
        {
            var methodData = new List<Method>();
            var typeData = new List<TypeInfo>();
            int resolvedSlots = 0, resolvedTypes = 0;
            while (methodData.Count < methods.Count || typeData.Count < types.Count ||
                   resolvedSlots < slots.Count || resolvedTypes < concrete.Count)
            {
                while (methodData.Count < methods.Count) methodData.Add(ReadMethod(methods[methodData.Count]));
                while (typeData.Count < types.Count) typeData.Add(Describe(types[typeData.Count]));
                for (int s = 0; s < slots.Count; ++s)
                    for (int t = s < resolvedSlots ? resolvedTypes : 0; t < concrete.Count; ++t)
                        Bind(slots[s], concrete[t]);
                resolvedSlots = slots.Count;
                resolvedTypes = concrete.Count;
                LinkReflected();
            }
            foreach (var entry in dispatch) methodData[entry.Key].overrides = entry.Value.ToArray();
            return new Data {
                methods = methodData.ToArray(), fields = fields.ToArray(), types = typeData.ToArray(),
                diagnostics = diagnostics.ToArray()
            };
        }

        void Bind(int id, Type type)
        {
            var method = methods[id] as MethodInfo;
            var owner = method?.DeclaringType;
            if (owner == null || !owner.IsAssignableFrom(type) || !IsManaged(type)) return;
            try
            {
                var definition = method.IsGenericMethod ? method.GetGenericMethodDefinition() : method;
                MethodInfo implementation = null;
                if (owner.IsInterface)
                {
                    var map = type.GetInterfaceMap(owner);
                    for (int i = 0; i < map.InterfaceMethods.Length; ++i)
                        if (SameSlot(map.InterfaceMethods[i], definition)) { implementation = map.TargetMethods[i]; break; }
                }
                else
                {
                    var root = definition.GetBaseDefinition();
                    for (Type c = type; c != null && implementation == null && c != owner; c = c.BaseType)
                        foreach (var candidate in c.GetMethods(Declared))
                            if (candidate.IsVirtual && candidate.Name == method.Name && SameSlot(candidate.GetBaseDefinition(), root))
                            {
                                implementation = candidate;
                                break;
                            }
                }
                if (implementation == null || implementation.IsAbstract || !IsManaged(implementation.DeclaringType)) return;
                if (implementation.IsGenericMethodDefinition && method.IsGenericMethod)
                    implementation = implementation.MakeGenericMethod(method.GetGenericArguments());
                int resolved = Add(implementation);
                if (resolved != id) dispatch[id].Add(new Override { type = Name(type), method = resolved });
            }
            catch (Exception error) { Diagnostic(Name(type) + "." + method.Name, error); }
        }

        static bool SameSlot(MethodInfo a, MethodInfo b)
        {
            return a.Module == b.Module && a.MetadataToken == b.MetadataToken;
        }

        void Diagnostic(string name, Exception error)
        {
            diagnostics.Add(name + ": " + error.GetType().Name + ": " + error.Message);
        }

        Method ReadMethod(MethodBase source)
        {
            var owner = source.DeclaringType;
            var result = new Method {
                owner = Name(owner), name = source.Name,
                returns = Name(source is MethodInfo m ? m.ReturnType : typeof(void)),
                args = Array.ConvertAll(source.GetParameters(), p => Name(p.ParameterType)),
                generics = source.IsGenericMethod ? Array.ConvertAll(source.GetGenericArguments(), Name) : Array.Empty<string>(),
                hasThis = !source.IsStatic, isPublic = source.IsPublic, isPrivate = source.IsPrivate,
                locals = Array.Empty<string>(), code = Array.Empty<string>(),
                handlers = Array.Empty<Handler>(), overrides = Array.Empty<Override>()
            };
            Track(owner);
            if (source is MethodInfo method) Track(method.ReturnType);
            foreach (var p in source.GetParameters()) Track(p.ParameterType);
            if (source.IsGenericMethod)
                foreach (var arg in source.GetGenericArguments()) Track(arg);
            if (owner == typeof(Type))
            {
                reflectsMethods |= source.Name == "GetMethod";
                reflectsProperties |= source.Name == "GetProperty";
                reflectsConstructors |= source.Name == "GetConstructor";
            }
            if (owner == typeof(Activator) && source.Name == "CreateInstance") reflectsConstructors = true;
            if (source.IsAbstract || !IsManaged(owner)) return result;
            try
            {
                var body = source.GetMethodBody();
                if (body == null)
                {
                    if (!typeof(Delegate).IsAssignableFrom(owner))
                        diagnostics.Add(result.owner + "." + result.name + ": no managed implementation.");
                    return result;
                }
                var locals = new string[body.LocalVariables.Count];
                foreach (var local in body.LocalVariables)
                {
                    locals[local.LocalIndex] = Name(local.LocalType);
                    Track(local.LocalType);
                }
                result.locals = locals;
                var offsets = new Dictionary<int, int>();
                var code = new List<string>();
                var jumps = new Dictionary<int, int[]>();
                using (var reader = new BinaryReader(new MemoryStream(body.GetILAsByteArray(), false)))
                {
                    var stream = reader.BaseStream;
                    while (stream.Position < stream.Length)
                    {
                        offsets[(int)stream.Position] = code.Count;
                        ushort token = reader.ReadByte();
                        if (token == 0xfe) token = (ushort)(0xfe00 | reader.ReadByte());
                        OpCode op;
                        if (!opcodes.TryGetValue(token, out op)) throw new InvalidDataException("Unknown opcode 0x" + token.ToString("x"));
                        string argument = ReadOperand(source, op, reader, code.Count, jumps);
                        code.Add(argument == null ? op.Name : op.Name + " " + argument);
                    }
                    offsets[(int)stream.Position] = code.Count;
                }
                foreach (var pair in jumps)
                    code[pair.Key] += " " + string.Join(",", Array.ConvertAll(pair.Value, x => offsets[x].ToString(CultureInfo.InvariantCulture)));
                var handlers = new List<Handler>();
                foreach (var clause in body.ExceptionHandlingClauses)
                {
                    bool catches = clause.Flags == ExceptionHandlingClauseOptions.Clause;
                    var kind = catches ? "catch" : clause.Flags.ToString().ToLowerInvariant();
                    handlers.Add(new Handler {
                        kind = kind, type = catches ? Name(clause.CatchType) : "",
                        start = offsets[clause.TryOffset], end = offsets[clause.TryOffset + clause.TryLength],
                        handler = offsets[clause.HandlerOffset], handlerEnd = offsets[clause.HandlerOffset + clause.HandlerLength],
                        filter = kind == "filter" ? offsets[clause.FilterOffset] : -1
                    });
                }
                result.handlers = handlers.ToArray();
                result.code = code.ToArray();
            }
            catch (Exception error) { Diagnostic(result.owner + "." + result.name, error); }
            return result;
        }

        string ReadOperand(MethodBase source, OpCode op, BinaryReader reader, int index, Dictionary<int, int[]> jumps)
        {
            var invariant = CultureInfo.InvariantCulture;
            switch (op.OperandType)
            {
                case OperandType.InlineNone: return null;
                case OperandType.ShortInlineI: return reader.ReadSByte().ToString(invariant);
                case OperandType.InlineI: return reader.ReadInt32().ToString(invariant);
                case OperandType.InlineI8: return reader.ReadInt64().ToString(invariant);
                case OperandType.InlineR: return reader.ReadDouble().ToString("R", invariant);
                case OperandType.ShortInlineR: return reader.ReadSingle().ToString("R", invariant);
                case OperandType.InlineVar: return reader.ReadUInt16().ToString(invariant);
                case OperandType.ShortInlineVar: return reader.ReadByte().ToString(invariant);
                case OperandType.InlineString:
                    string literal = source.Module.ResolveString(reader.ReadInt32());
                    if (literal.Length <= 256) memberNames.Add(literal);
                    return literal;
                case OperandType.ShortInlineBrTarget:
                case OperandType.InlineBrTarget:
                    int delta = op.OperandType == OperandType.InlineBrTarget ? reader.ReadInt32() : reader.ReadSByte();
                    jumps[index] = new[] { (int)reader.BaseStream.Position + delta };
                    return null;
                case OperandType.InlineSwitch:
                    int count = reader.ReadInt32();
                    if (count < 0 || count > (reader.BaseStream.Length - reader.BaseStream.Position) / 4)
                        throw new InvalidDataException("Invalid switch size");
                    var branches = new int[count];
                    int origin = (int)reader.BaseStream.Position + count * 4;
                    for (int i = 0; i < count; ++i) branches[i] = origin + reader.ReadInt32();
                    jumps[index] = branches;
                    return null;
                case OperandType.InlineSig:
                    diagnostics.Add(Name(source.DeclaringType) + "." + source.Name + ": standalone call signature " + op.Name);
                    return Convert.ToBase64String(source.Module.ResolveSignature(reader.ReadInt32()));
            }
            int token = reader.ReadInt32();
            Type[] typeArgs = source.DeclaringType.IsGenericType ? source.DeclaringType.GetGenericArguments() : null;
            Type[] methodArgs = source.IsGenericMethod ? source.GetGenericArguments() : null;
            bool tagged = op.OperandType == OperandType.InlineTok;
            var member = source.Module.ResolveMember(token, typeArgs, methodArgs);
            if (member is MethodBase method)
            {
                if (op == OpCodes.Newobj) Register(method.DeclaringType);
                int id = op == OpCodes.Callvirt || op == OpCodes.Ldvirtftn ? Slot(method) : Add(method);
                return (tagged ? "m:" : "") + id.ToString(invariant);
            }
            if (member is FieldInfo field)
                return (tagged ? "f:" : "") + AddField(field).ToString(invariant);
            if (member is Type type)
            {
                Track(type);
                if (tagged) literalTypes.Add(type);
                return (tagged ? "t:" : "") + Name(type);
            }
            throw new InvalidDataException("Unhandled operand type " + op.OperandType);
        }

        static Dictionary<ushort, OpCode> ReadOpcodes()
        {
            var map = new Dictionary<ushort, OpCode>();
            foreach (var field in typeof(OpCodes).GetFields(BindingFlags.Static | BindingFlags.Public))
                if (field.FieldType == typeof(OpCode))
                {
                    var op = (OpCode)field.GetValue(null);
                    map[unchecked((ushort)op.Value)] = op;
                }
            return map;
        }
    }
}
