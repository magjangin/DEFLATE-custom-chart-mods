using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;

namespace SignatureDumper
{
    public class TypeSignatureInfo
    {
        public string Namespace { get; set; }
        public string Name { get; set; }
        public string RawTypeName { get; set; }
        /// <summary>중첩 타입이면 바깥 타입 체인 (예: "Outer+Inner"), 아니면 null.</summary>
        public string DeclaringTypeName { get; set; }
        public string FullName { get; set; }
        public string Kind { get; set; } // class, struct, interface, enum, delegate
        public string AccessModifiers { get; set; }
        public string BaseType { get; set; }
        public List<string> Interfaces { get; set; } = new List<string>();
        public List<string> EnumMembers { get; set; } = new List<string>();
        public List<string> Fields { get; set; } = new List<string>();
        public List<string> Properties { get; set; } = new List<string>();
        public List<string> Events { get; set; } = new List<string>();
        public List<string> Constructors { get; set; } = new List<string>();
        public List<string> Methods { get; set; } = new List<string>();
    }

    public class SignatureDumperOptions
    {
        public string GameDirectory { get; set; } = @"H:\steam\steamapps\common\DEFLATE";
        public string TargetAssemblyPath { get; set; }
        public string OutputDirectory { get; set; } = AppDomain.CurrentDomain.BaseDirectory;
        public bool DumpCSharpSignatures { get; set; } = false;
        public bool DumpJsonMetadata { get; set; } = false;
        public bool DumpSummaryText { get; set; } = false;
        public bool DumpIndividualFiles { get; set; } = true;
        public string DecompileFolderName { get; set; } = "Decompiled";
    }

    public partial class AssemblySignatureDumper
    {
        private static readonly HashSet<char> InvalidFileNameChars = new HashSet<char>(
            Path.GetInvalidFileNameChars().Concat(new[] { '<', '>', ':', '*', '?', '"', '|', '/' }));

        private readonly SignatureDumperOptions _options;

        public AssemblySignatureDumper(SignatureDumperOptions options)
        {
            _options = options ?? new SignatureDumperOptions();
        }

        private List<string> BuildSearchDirectories(string primaryDir)
        {
            var dirs = new List<string>
            {
                primaryDir,
                Path.Combine(_options.GameDirectory, "MelonLoader", "net6"),
                Path.Combine(_options.GameDirectory, "MelonLoader", "net472"),
                Path.Combine(_options.GameDirectory, "MelonLoader", "net35"),
                Path.Combine(_options.GameDirectory, "MelonLoader", "Dependencies"),
                Path.Combine(_options.GameDirectory, "MelonLoader", "Dependencies", "Il2CppAssemblyGenerator", "Cpp2IL", "cpp2il_out")
            };

            if (Directory.Exists(_options.GameDirectory))
            {
                foreach (var dataDir in Directory.GetDirectories(_options.GameDirectory, "*_Data"))
                {
                    dirs.Add(Path.Combine(dataDir, "Managed"));
                }
            }

            return dirs
                .Where(d => !string.IsNullOrEmpty(d))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        public void Dump()
        {
            string assemblyPath = _options.TargetAssemblyPath;

            if (string.IsNullOrEmpty(assemblyPath))
            {
                string il2cppPath = Path.Combine(_options.GameDirectory, "MelonLoader", "Il2CppAssemblies", "Assembly-CSharp.dll");
                string managedPath = Directory.Exists(_options.GameDirectory)
                    ? Directory.GetDirectories(_options.GameDirectory, "*_Data")
                        .Select(dataDir => Path.Combine(dataDir, "Managed", "Assembly-CSharp.dll"))
                        .FirstOrDefault(File.Exists)
                    : null;

                if (File.Exists(il2cppPath))
                {
                    assemblyPath = il2cppPath;
                }
                else if (managedPath != null)
                {
                    assemblyPath = managedPath;
                }
                else
                {
                    throw new FileNotFoundException($"Assembly-CSharp.dll not found in default paths: '{il2cppPath}' or '<GameDir>\\*_Data\\Managed\\Assembly-CSharp.dll'");
                }
            }

            Console.WriteLine($"[SignatureDumper] Target Assembly: {assemblyPath}");
            string searchDir = Path.GetDirectoryName(assemblyPath);
            var searchDirs = BuildSearchDirectories(searchDir);

            ResolveEventHandler resolveHandler = (sender, args) =>
            {
                try
                {
                    var asmName = new AssemblyName(args.Name).Name + ".dll";
                    for (int i = 0; i < searchDirs.Count; i++)
                    {
                        string path = Path.Combine(searchDirs[i], asmName);
                        if (File.Exists(path))
                        {
                            return Assembly.LoadFrom(path);
                        }
                    }
                }
                catch { }
                return null;
            };

            AppDomain.CurrentDomain.AssemblyResolve += resolveHandler;
            try
            {
                Assembly asm = Assembly.LoadFrom(assemblyPath);
                Type[] types;

                try
                {
                    types = asm.GetTypes();
                }
                catch (ReflectionTypeLoadException ex)
                {
                    types = ex.Types.Where(t => t != null).ToArray();
                    Console.WriteLine($"[SignatureDumper] Warning: Loaded {types.Length} types with some unresolved dependencies.");
                }

                Console.WriteLine($"[SignatureDumper] Analyzing {types.Length} types...");

                List<TypeSignatureInfo> infos = new List<TypeSignatureInfo>();

                foreach (var type in types.OrderBy(t => t.Namespace).ThenBy(t => t.Name))
                {
                    try
                    {
                        infos.Add(AnalyzeType(type));
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"[SignatureDumper] Error analyzing type '{type.FullName}': {ex.Message}");
                    }
                }

                Directory.CreateDirectory(_options.OutputDirectory);
                string asmBaseName = Path.GetFileNameWithoutExtension(assemblyPath);

                if (_options.DumpCSharpSignatures)
                {
                    string csPath = Path.Combine(_options.OutputDirectory, $"{asmBaseName}_Signatures.cs");
                    WriteCSharpSignatures(csPath, asmBaseName, infos);
                    Console.WriteLine($"[SignatureDumper] Dumped single C# signature file to: {csPath}");
                }

                if (_options.DumpIndividualFiles)
                {
                    string decompileDir = Path.Combine(_options.OutputDirectory, _options.DecompileFolderName);
                    if (WriteIndividualFiles(decompileDir, infos))
                    {
                        Console.WriteLine($"[SignatureDumper] Generated {infos.Count} individual C# files in folder: {decompileDir}");
                        string infoPath = WriteDumpInfo(decompileDir, assemblyPath, infos.Count);
                        Console.WriteLine($"[SignatureDumper] Recorded dump source (SHA256) to: {infoPath}");
                    }
                }

                if (_options.DumpSummaryText)
                {
                    string summaryPath = Path.Combine(_options.OutputDirectory, $"{asmBaseName}_Summary.txt");
                    WriteSummaryText(summaryPath, asmBaseName, infos);
                    Console.WriteLine($"[SignatureDumper] Dumped Summary to: {summaryPath}");
                }

                if (_options.DumpJsonMetadata)
                {
                    string jsonPath = Path.Combine(_options.OutputDirectory, $"{asmBaseName}_Signatures.json");
                    WriteJsonMetadata(jsonPath, infos);
                    Console.WriteLine($"[SignatureDumper] Dumped JSON metadata to: {jsonPath}");
                }
            }
            finally
            {
                AppDomain.CurrentDomain.AssemblyResolve -= resolveHandler;
            }
        }

        private TypeSignatureInfo AnalyzeType(Type type)
        {
            var info = new TypeSignatureInfo
            {
                Namespace = type.Namespace ?? "<global>",
                Name = GetTypeName(type, qualifyIl2CppSystem: false),
                RawTypeName = type.Name,
                DeclaringTypeName = GetDeclaringChain(type),
                FullName = type.FullName ?? type.Name,
                AccessModifiers = GetTypeAccessModifier(type)
            };

            if (type.IsEnum)
            {
                info.Kind = "enum";
                PopulateEnumMembers(type, info);
                return info;
            }

            if (type.IsInterface) info.Kind = "interface";
            else if (typeof(Delegate).IsAssignableFrom(type)) info.Kind = "delegate";
            else if (type.IsValueType) info.Kind = "struct";
            else info.Kind = "class";

            if (type.IsAbstract && type.IsSealed) info.AccessModifiers += " static";
            else if (type.IsAbstract && !type.IsInterface) info.AccessModifiers += " abstract";
            else if (type.IsSealed && !type.IsValueType) info.AccessModifiers += " sealed";

            if (type.BaseType != null && type.BaseType != typeof(object) && type.BaseType != typeof(ValueType))
            {
                info.BaseType = GetTypeName(type.BaseType);
            }

            foreach (var iface in type.GetInterfaces())
            {
                info.Interfaces.Add(GetTypeName(iface));
            }

            PopulateTypeMembers(type, info);
            return info;
        }

        private static string GetTypeAccessModifier(Type type)
        {
            if (type.IsPublic || type.IsNestedPublic) return "public";
            if (type.IsNestedPrivate) return "private";
            if (type.IsNestedFamily) return "protected";
            if (type.IsNestedAssembly || type.IsNotPublic) return "internal";
            if (type.IsNestedFamORAssem) return "protected internal";
            if (type.IsNestedFamANDAssem) return "private protected";
            return "internal";
        }

        private static void PopulateEnumMembers(Type type, TypeSignatureInfo info)
        {
            Type underlying = Enum.GetUnderlyingType(type);
            foreach (var name in Enum.GetNames(type))
            {
                try
                {
                    var val = Convert.ChangeType(Enum.Parse(type, name), underlying, System.Globalization.CultureInfo.InvariantCulture);
                    info.EnumMembers.Add($"{name} = {val}");
                }
                catch
                {
                    info.EnumMembers.Add(name);
                }
            }
        }

        private void PopulateTypeMembers(Type type, TypeSignatureInfo info)
        {
            const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

            foreach (var field in type.GetFields(flags))
            {
                try
                {
                    if (field.IsSpecialName) continue;
                    string mods = GetFieldModifiers(field);
                    string fType = GetTypeName(field.FieldType);
                    string val = "";
                    if (field.IsLiteral && !field.IsInitOnly)
                    {
                        try { val = $" = {FormatLiteral(field.GetRawConstantValue())}"; } catch { }
                    }
                    info.Fields.Add($"{mods} {fType} {field.Name}{val};");
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[SignatureDumper] Warning: skipped field '{type.FullName}.{field.Name}': {ex.GetType().Name}");
                }
            }

            foreach (var prop in type.GetProperties(flags))
            {
                try
                {
                    string pType = GetTypeName(prop.PropertyType);
                    var getMethod = prop.GetGetMethod(true);
                    var setMethod = prop.GetSetMethod(true);

                    string getStr = getMethod != null ? (getMethod.IsPublic ? "get; " : $"{GetMethodAccess(getMethod)} get; ") : "";
                    string setStr = setMethod != null ? (setMethod.IsPublic ? "set; " : $"{GetMethodAccess(setMethod)} set; ") : "";
                    string access = getMethod != null ? GetMethodAccess(getMethod) : (setMethod != null ? GetMethodAccess(setMethod) : "public");
                    if ((getMethod ?? setMethod)?.IsStatic == true) access += " static";

                    info.Properties.Add($"{access} {pType} {prop.Name} {{ {getStr}{setStr}}}");
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[SignatureDumper] Warning: skipped property '{type.FullName}.{prop.Name}': {ex.GetType().Name}");
                }
            }

            foreach (var ev in type.GetEvents(flags))
            {
                try
                {
                    string eType = GetTypeName(ev.EventHandlerType);
                    info.Events.Add($"public event {eType} {ev.Name};");
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[SignatureDumper] Warning: skipped event '{type.FullName}.{ev.Name}': {ex.GetType().Name}");
                }
            }

            foreach (var ctor in type.GetConstructors(flags))
            {
                try
                {
                    string access = GetMethodAccess(ctor);
                    string paramsStr = string.Join(", ", ctor.GetParameters().Select(FormatParameter));
                    info.Constructors.Add($"{access} {info.Name}({paramsStr});");
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[SignatureDumper] Warning: skipped ctor '{type.FullName}': {ex.GetType().Name}");
                }
            }

            foreach (var method in type.GetMethods(flags))
            {
                try
                {
                    if (method.IsSpecialName) continue;
                    string access = GetMethodAccess(method);
                    string mods = GetMethodModifiers(method);
                    string retType = GetTypeName(method.ReturnType);
                    string paramsStr = string.Join(", ", method.GetParameters().Select(FormatParameter));
                    string genArgs = method.IsGenericMethod ? $"<{string.Join(", ", method.GetGenericArguments().Select(t => t.Name))}>" : "";

                    info.Methods.Add($"{access}{mods} {retType} {method.Name}{genArgs}({paramsStr});");
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[SignatureDumper] Warning: skipped method '{type.FullName}.{method.Name}': {ex.GetType().Name}");
                }
            }
        }

        private string FormatParameter(ParameterInfo p)
        {
            string prefix = "";
            if (p.IsOut) prefix = "out ";
            else if (p.ParameterType.IsByRef) prefix = "ref ";
            else if (p.IsDefined(typeof(ParamArrayAttribute), false)) prefix = "params ";

            string typeName = GetTypeName(p.ParameterType.IsByRef ? p.ParameterType.GetElementType() : p.ParameterType);
            string def = "";

            if (p.HasDefaultValue)
            {
                def = $" = {FormatLiteral(p.DefaultValue)}";
            }

            return $"{prefix}{typeName} {p.Name}{def}";
        }

        private string FormatLiteral(object value)
        {
            switch (value)
            {
                case null: return "null";
                case string s: return $"\"{EscapeJson(s)}\"";
                case char c: return $"'{(c == '\'' ? "\\'" : EscapeJson(c.ToString()))}'";
                case bool b: return b ? "true" : "false";
                case IFormattable f: return f.ToString(null, System.Globalization.CultureInfo.InvariantCulture);
                default: return value.ToString();
            }
        }

        private string GetFieldModifiers(FieldInfo f)
        {
            string access = f.IsPublic ? "public"
                : f.IsPrivate ? "private"
                : f.IsFamily ? "protected"
                : f.IsFamilyOrAssembly ? "protected internal"
                : f.IsFamilyAndAssembly ? "private protected"
                : "internal";
            if (f.IsLiteral) return $"{access} const";
            if (f.IsStatic && f.IsInitOnly) return $"{access} static readonly";
            if (f.IsStatic) return $"{access} static";
            if (f.IsInitOnly) return $"{access} readonly";
            return access;
        }

        private string GetMethodAccess(MethodBase m)
        {
            if (m.IsPublic) return "public";
            if (m.IsPrivate) return "private";
            if (m.IsFamily) return "protected";
            if (m.IsAssembly) return "internal";
            if (m.IsFamilyOrAssembly) return "protected internal";
            if (m.IsFamilyAndAssembly) return "private protected";
            return "internal";
        }

        private string GetMethodModifiers(MethodBase m)
        {
            var parts = new List<string>();
            if (m.IsStatic) parts.Add("static");

            // 베이스 클래스 메서드를 재정의한 경우 virtual이 아니라 override로 표기
            bool isOverride = m is MethodInfo mi && mi.IsVirtual &&
                mi.GetBaseDefinition().DeclaringType != mi.DeclaringType;

            if (m.IsAbstract) parts.Add(isOverride ? "abstract override" : "abstract");
            else if (isOverride) parts.Add(m.IsFinal ? "sealed override" : "override");
            else if (m.IsVirtual && !m.IsFinal) parts.Add("virtual");
            return parts.Count > 0 ? " " + string.Join(" ", parts) : "";
        }

        private string GetDeclaringChain(Type t)
        {
            if (!t.IsNested) return null;
            var chain = new List<string>();
            for (var d = t.DeclaringType; d != null; d = d.DeclaringType)
            {
                chain.Insert(0, d.Name);
            }
            return string.Join("+", chain);
        }

        private string GetTypeName(Type t) => GetTypeName(t, qualifyIl2CppSystem: true);

        /// <param name="qualifyIl2CppSystem">false면 선언부(타입 자신의 이름)용으로 네임스페이스를 붙이지 않는다.</param>
        private string GetTypeName(Type t, bool qualifyIl2CppSystem)
        {
            if (t == null) return "void";
            if (t == typeof(void)) return "void";
            if (t == typeof(int)) return "int";
            if (t == typeof(uint)) return "uint";
            if (t == typeof(long)) return "long";
            if (t == typeof(ulong)) return "ulong";
            if (t == typeof(short)) return "short";
            if (t == typeof(ushort)) return "ushort";
            if (t == typeof(byte)) return "byte";
            if (t == typeof(sbyte)) return "sbyte";
            if (t == typeof(char)) return "char";
            if (t == typeof(bool)) return "bool";
            if (t == typeof(float)) return "float";
            if (t == typeof(double)) return "double";
            if (t == typeof(decimal)) return "decimal";
            if (t == typeof(string)) return "string";
            if (t == typeof(object)) return "object";

            if (t.IsGenericParameter) return t.Name;
            if (t.IsByRef) return GetTypeName(t.GetElementType());
            if (t.IsArray) return $"{GetTypeName(t.GetElementType())}[{new string(',', t.GetArrayRank() - 1)}]";

            // Il2CppInterop은 mscorlib 타입을 Il2CppSystem.* 로 옮겨 생성한다.
            // 이름만 쓰면 System.Collections.Generic.List / System.Action 과 구분이 안 되므로 네임스페이스까지 남긴다.
            string prefix = qualifyIl2CppSystem && t.Namespace != null && t.Namespace.StartsWith("Il2CppSystem", StringComparison.Ordinal)
                ? t.Namespace + "."
                : "";

            if (t.IsGenericType)
            {
                string genericName = t.Name.Split('`')[0];
                var typeArgs = string.Join(", ", t.GetGenericArguments().Select(GetTypeName));
                return $"{prefix}{genericName}<{typeArgs}>";
            }

            return prefix + t.Name;
        }
    }
}
