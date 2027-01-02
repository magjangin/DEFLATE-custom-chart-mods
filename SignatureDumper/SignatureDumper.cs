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
                try
                {
                    foreach (var dataDir in Directory.GetDirectories(_options.GameDirectory, "*_Data"))
                    {
                        dirs.Add(Path.Combine(dataDir, "Managed"));
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[SignatureDumper] Warning: failed to scan *_Data directories: {ex.Message}");
                }
            }

            return dirs
                .Where(d => !string.IsNullOrEmpty(d))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        public void Dump()
        {
            string assemblyPath = string.IsNullOrEmpty(_options.TargetAssemblyPath) ? FindGameAssembly() : _options.TargetAssemblyPath;
            Console.WriteLine($"[SignatureDumper] Target Assembly: {assemblyPath}");

            var searchDirs = BuildSearchDirectories(Path.GetDirectoryName(assemblyPath));
            ResolveEventHandler resolveHandler = (sender, args) => LoadFromFirst(searchDirs, args.Name);
            AppDomain.CurrentDomain.AssemblyResolve += resolveHandler;
            try
            {
                var infos = AnalyzeTypes(LoadTypes(assemblyPath));
                Directory.CreateDirectory(_options.OutputDirectory);
                WriteOutputs(assemblyPath, infos);
            }
            finally
            {
                AppDomain.CurrentDomain.AssemblyResolve -= resolveHandler;
            }
        }

        private string FindGameAssembly()
        {
            string il2cppPath = Path.Combine(_options.GameDirectory, "MelonLoader", "Il2CppAssemblies", "Assembly-CSharp.dll");
            if (File.Exists(il2cppPath)) return il2cppPath;

            string managedPath = Directory.Exists(_options.GameDirectory)
                ? Directory.GetDirectories(_options.GameDirectory, "*_Data")
                    .Select(dataDir => Path.Combine(dataDir, "Managed", "Assembly-CSharp.dll"))
                    .FirstOrDefault(File.Exists)
                : null;
            return managedPath
                ?? throw new FileNotFoundException($"Assembly-CSharp.dll not found in default paths: '{il2cppPath}' or '<GameDir>\\*_Data\\Managed\\Assembly-CSharp.dll'");
        }

        private static Assembly LoadFromFirst(List<string> directories, string assemblyName)
        {
            try
            {
                string file = new AssemblyName(assemblyName).Name + ".dll";
                string path = directories.Select(d => Path.Combine(d, file)).FirstOrDefault(File.Exists);
                return path == null ? null : Assembly.LoadFrom(path);
            }
            catch
            {
                return null;
            }
        }

        private static Type[] LoadTypes(string assemblyPath)
        {
            try
            {
                return Assembly.LoadFrom(assemblyPath).GetTypes();
            }
            catch (ReflectionTypeLoadException ex)
            {
                var types = ex.Types.Where(t => t != null).ToArray();
                Console.WriteLine($"[SignatureDumper] Warning: Loaded {types.Length} types with some unresolved dependencies.");
                return types;
            }
        }

        private List<TypeSignatureInfo> AnalyzeTypes(Type[] types)
        {
            Console.WriteLine($"[SignatureDumper] Analyzing {types.Length} types...");
            var infos = new List<TypeSignatureInfo>();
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
            return infos;
        }

        private void WriteOutputs(string assemblyPath, List<TypeSignatureInfo> infos)
        {
            string asmBaseName = Path.GetFileNameWithoutExtension(assemblyPath);
            string OutputPath(string suffix) => Path.Combine(_options.OutputDirectory, asmBaseName + suffix);

            if (_options.DumpCSharpSignatures)
            {
                WriteCSharpSignatures(OutputPath("_Signatures.cs"), asmBaseName, infos);
                Console.WriteLine($"[SignatureDumper] Dumped single C# signature file to: {OutputPath("_Signatures.cs")}");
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
                WriteSummaryText(OutputPath("_Summary.txt"), asmBaseName, infos);
                Console.WriteLine($"[SignatureDumper] Dumped Summary to: {OutputPath("_Summary.txt")}");
            }

            if (_options.DumpJsonMetadata)
            {
                WriteJsonMetadata(OutputPath("_Signatures.json"), infos);
                Console.WriteLine($"[SignatureDumper] Dumped JSON metadata to: {OutputPath("_Signatures.json")}");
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

            Collect(type, "field", type.GetFields(flags).Where(f => !f.IsSpecialName), info.Fields, DescribeField);
            Collect(type, "property", type.GetProperties(flags), info.Properties, DescribeProperty);
            Collect(type, "event", type.GetEvents(flags), info.Events, e => $"public event {GetTypeName(e.EventHandlerType)} {e.Name};");
            Collect(type, "ctor", type.GetConstructors(flags), info.Constructors, c => $"{GetMethodAccess(c)} {info.Name}({FormatParameters(c)});");
            Collect(type, "method", type.GetMethods(flags).Where(m => !m.IsSpecialName), info.Methods, DescribeMethod);
        }

        /// <summary>참조를 못 찾는 멤버 하나 때문에 타입 전체가 빠지지 않게, 실패한 멤버만 건너뛴다.</summary>
        private static void Collect<T>(Type type, string kind, IEnumerable<T> members, List<string> output, Func<T, string> describe)
            where T : MemberInfo
        {
            foreach (var member in members)
            {
                try
                {
                    output.Add(describe(member));
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[SignatureDumper] Warning: skipped {kind} '{type.FullName}.{member.Name}': {ex.GetType().Name}");
                }
            }
        }

        private string DescribeField(FieldInfo field)
        {
            string value = "";
            if (field.IsLiteral && !field.IsInitOnly)
            {
                try { value = $" = {FormatLiteral(field.GetRawConstantValue())}"; } catch { }
            }
            return $"{GetFieldModifiers(field)} {GetTypeName(field.FieldType)} {field.Name}{value};";
        }

        private string DescribeProperty(PropertyInfo prop)
        {
            var getter = prop.GetGetMethod(true);
            var setter = prop.GetSetMethod(true);
            string Accessor(MethodInfo method, string keyword)
                => method == null ? "" : method.IsPublic ? $"{keyword}; " : $"{GetMethodAccess(method)} {keyword}; ";

            var first = getter ?? setter;
            string access = first != null ? GetMethodAccess(first) : "public";
            if (first?.IsStatic == true) access += " static";
            return $"{access} {GetTypeName(prop.PropertyType)} {prop.Name} {{ {Accessor(getter, "get")}{Accessor(setter, "set")}}}";
        }

        private string DescribeMethod(MethodInfo method)
        {
            string genArgs = method.IsGenericMethod ? $"<{string.Join(", ", method.GetGenericArguments().Select(t => t.Name))}>" : "";
            return $"{GetMethodAccess(method)}{GetMethodModifiers(method)} {GetTypeName(method.ReturnType)} {method.Name}{genArgs}({FormatParameters(method)});";
        }

        private string FormatParameters(MethodBase method) => string.Join(", ", method.GetParameters().Select(FormatParameter));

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

        private static readonly Dictionary<Type, string> CSharpKeywords = new Dictionary<Type, string>
        {
            [typeof(void)] = "void", [typeof(bool)] = "bool", [typeof(char)] = "char", [typeof(string)] = "string", [typeof(object)] = "object",
            [typeof(byte)] = "byte", [typeof(sbyte)] = "sbyte", [typeof(short)] = "short", [typeof(ushort)] = "ushort",
            [typeof(int)] = "int", [typeof(uint)] = "uint", [typeof(long)] = "long", [typeof(ulong)] = "ulong",
            [typeof(float)] = "float", [typeof(double)] = "double", [typeof(decimal)] = "decimal",
        };

        private string GetTypeName(Type t) => GetTypeName(t, qualifyIl2CppSystem: true);

        /// <param name="qualifyIl2CppSystem">false면 선언부(타입 자신의 이름)용으로 네임스페이스를 붙이지 않는다.</param>
        private string GetTypeName(Type t, bool qualifyIl2CppSystem)
        {
            if (t == null) return "void";
            if (CSharpKeywords.TryGetValue(t, out string keyword)) return keyword;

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
