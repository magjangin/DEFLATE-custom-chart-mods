using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace SignatureDumper
{
    public partial class AssemblySignatureDumper
    {
        /// <summary>덤프 폴더에 남기는 원본 기록 파일 이름 (tools/check_hook_targets.py의 DUMP_INFO_NAME과 같아야 함).</summary>
        internal const string DumpInfoFileName = "dump-info.json";

        /// <returns>새로 썼으면 true, 분석된 타입이 없어 기존 폴더를 보존했으면 false.</returns>
        private bool WriteIndividualFiles(string decompileDir, List<TypeSignatureInfo> infos)
        {
            if (infos == null || infos.Count == 0)
            {
                Console.WriteLine("[SignatureDumper] Warning: No types analyzed; preserving existing Decompiled/ folder.");
                return false;
            }

            if (Directory.Exists(decompileDir))
            {
                Directory.Delete(decompileDir, true);
            }
            Directory.CreateDirectory(decompileDir);
            var createdDirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { decompileDir };

            foreach (var info in infos)
            {
                string nsPath = BuildSafeNamespacePath(info.Namespace);
                string targetDir = Path.Combine(decompileDir, nsPath);
                if (createdDirs.Add(targetDir))
                {
                    Directory.CreateDirectory(targetDir);
                }

                // 중첩 타입은 바깥 타입 이름을 붙인다 (예: 클래스마다 있는 __c 가 한 파일에 덮어써지는 것 방지)
                string baseName = info.RawTypeName ?? info.Name;
                if (!string.IsNullOrEmpty(info.DeclaringTypeName)) baseName = $"{info.DeclaringTypeName}+{baseName}";
                string safeFileName = SanitizeFileName(baseName) + ".cs";
                string filePath = Path.Combine(targetDir, safeFileName);

                using (var writer = new StreamWriter(filePath, false, Encoding.UTF8))
                {
                    writer.WriteLine("using System;");
                    writer.WriteLine("using System.Collections.Generic;");
                    writer.WriteLine("using UnityEngine;");
                    writer.WriteLine();

                    string nsHeader = info.Namespace == "<global>" || string.IsNullOrEmpty(info.Namespace) ? "Global" : info.Namespace;
                    writer.WriteLine($"namespace {nsHeader}");
                    writer.WriteLine("{");

                    string nestedComment = !string.IsNullOrEmpty(info.DeclaringTypeName)
                        ? $"// Nested in: {info.DeclaringTypeName}"
                        : null;
                    WriteTypeDeclaration(writer, info, nestedComment, trailingBlankLine: false);

                    writer.WriteLine("}");
                }
            }
            return true;
        }

        /// <summary>
        /// 덤프 원본 기록(<see cref="DumpInfoFileName"/>)을 덤프 폴더에 쓴다. <c>tools/check_hook_targets.py</c>가 원본의
        /// 지금 SHA256과 비교해, 게임·MelonLoader 업데이트 뒤 재덤프를 잊은 낡은 덤프로 "모든 훅 일치"를 내지 않게 한다(STALE_DUMP).
        /// </summary>
        private string WriteDumpInfo(string decompileDir, string sourcePath, int typeCount)
        {
            var source = new FileInfo(sourcePath);
            string sha;
            using (var sha256 = SHA256.Create())
            using (var stream = new FileStream(sourcePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                sha = BitConverter.ToString(sha256.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
            }

            var sb = new StringBuilder();
            sb.Append("{\n");
            sb.Append($"  \"source\": \"{EscapeJson(source.FullName)}\",\n");
            sb.Append($"  \"sourceSha256\": \"{sha}\",\n");
            sb.Append($"  \"sourceLength\": {source.Length.ToString(CultureInfo.InvariantCulture)},\n");
            sb.Append($"  \"sourceLastWriteUtc\": \"{source.LastWriteTimeUtc.ToString("o", CultureInfo.InvariantCulture)}\",\n");
            sb.Append($"  \"typeCount\": {typeCount.ToString(CultureInfo.InvariantCulture)},\n");
            sb.Append($"  \"dumpedAtUtc\": \"{DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture)}\"\n");
            sb.Append("}\n");

            string path = Path.Combine(decompileDir, DumpInfoFileName);
            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
            return path;
        }

        private void WriteTypeDeclaration(StreamWriter writer, TypeSignatureInfo info, string declaringTypeComment, bool trailingBlankLine)
        {
            if (!string.IsNullOrEmpty(declaringTypeComment))
            {
                writer.WriteLine($"    {declaringTypeComment}");
            }

            string baseClause = "";
            var bases = new List<string>();
            if (!string.IsNullOrEmpty(info.BaseType)) bases.Add(info.BaseType);
            if (info.Interfaces != null && info.Interfaces.Count > 0) bases.AddRange(info.Interfaces);
            if (bases.Count > 0) baseClause = $" : {string.Join(", ", bases)}";

            writer.WriteLine($"    {info.AccessModifiers} {info.Kind} {info.Name}{baseClause}");
            writer.WriteLine("    {");

            if (info.Kind == "enum")
            {
                foreach (var member in info.EnumMembers)
                {
                    writer.WriteLine($"        {member},");
                }
            }
            else
            {
                if (info.Fields.Count > 0)
                {
                    writer.WriteLine("        // Fields");
                    foreach (var field in info.Fields) writer.WriteLine($"        {field}");
                    writer.WriteLine();
                }

                if (info.Properties.Count > 0)
                {
                    writer.WriteLine("        // Properties");
                    foreach (var prop in info.Properties) writer.WriteLine($"        {prop}");
                    writer.WriteLine();
                }

                if (info.Events.Count > 0)
                {
                    writer.WriteLine("        // Events");
                    foreach (var ev in info.Events) writer.WriteLine($"        {ev}");
                    writer.WriteLine();
                }

                if (info.Constructors.Count > 0)
                {
                    writer.WriteLine("        // Constructors");
                    foreach (var ctor in info.Constructors) writer.WriteLine($"        {ctor}");
                    writer.WriteLine();
                }

                if (info.Methods.Count > 0)
                {
                    writer.WriteLine("        // Methods");
                    foreach (var method in info.Methods) writer.WriteLine($"        {method}");
                }
            }

            writer.WriteLine(trailingBlankLine ? "    }\n" : "    }");
        }

        private static readonly HashSet<string> WindowsReservedDeviceNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "CON", "PRN", "AUX", "NUL", "CONIN$", "CONOUT$",
            "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
            "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"
        };

        private string BuildSafeNamespacePath(string ns)
        {
            if (ns == "<global>" || string.IsNullOrEmpty(ns)) return "Global";
            string[] parts = ns.Split('.');
            for (int i = 0; i < parts.Length; i++)
            {
                parts[i] = SanitizeFileName(parts[i]);
            }
            return Path.Combine(parts);
        }

        private string SanitizeFileName(string fileName)
        {
            if (string.IsNullOrEmpty(fileName)) return "_";
            var sb = new StringBuilder(fileName.Length);
            foreach (char c in fileName)
            {
                if (InvalidFileNameChars.Contains(c))
                {
                    sb.Append('_');
                }
                else
                {
                    sb.Append(c);
                }
            }
            string cleaned = sb.ToString().TrimEnd('.', ' ');
            if (cleaned.Length == 0) return "_";
            int dot = cleaned.IndexOf('.');
            string stem = dot >= 0 ? cleaned.Substring(0, dot) : cleaned;
            return WindowsReservedDeviceNames.Contains(stem) ? "_" + cleaned : cleaned;
        }

        private void WriteCSharpSignatures(string filePath, string asmName, List<TypeSignatureInfo> infos)
        {
            using (var writer = new StreamWriter(filePath, false, Encoding.UTF8))
            {
                writer.WriteLine($"// ==========================================================================");
                writer.WriteLine($"// Assembly Signature Dump for: {asmName}");
                writer.WriteLine($"// Generated on: {DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)}");
                writer.WriteLine($"// Total Types: {infos.Count}");
                writer.WriteLine($"// ==========================================================================\n");

                var groups = infos.GroupBy(i => i.Namespace).OrderBy(g => g.Key);

                foreach (var group in groups)
                {
                    writer.WriteLine($"namespace {group.Key}");
                    writer.WriteLine("{");

                    foreach (var info in group)
                    {
                        WriteTypeDeclaration(writer, info, declaringTypeComment: null, trailingBlankLine: true);
                    }

                    writer.WriteLine("}\n");
                }
            }
        }

        private void WriteSummaryText(string filePath, string asmName, List<TypeSignatureInfo> infos)
        {
            int classCount = 0, structCount = 0, enumCount = 0, interfaceCount = 0, delegateCount = 0;
            int totalMethods = 0, totalFields = 0, totalProperties = 0;
            for (int i = 0; i < infos.Count; i++)
            {
                var item = infos[i];
                switch (item.Kind)
                {
                    case "class": classCount++; break;
                    case "struct": structCount++; break;
                    case "enum": enumCount++; break;
                    case "interface": interfaceCount++; break;
                    case "delegate": delegateCount++; break;
                }
                totalMethods += item.Methods.Count;
                totalFields += item.Fields.Count;
                totalProperties += item.Properties.Count;
            }

            using (var writer = new StreamWriter(filePath, false, Encoding.UTF8))
            {
                writer.WriteLine("==========================================================================");
                writer.WriteLine($"  ASSEMBLY SIGNATURE DUMP SUMMARY - {asmName}");
                writer.WriteLine("==========================================================================");
                writer.WriteLine($"Generated At    : {DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)}");
                writer.WriteLine($"Total Types     : {infos.Count}");
                writer.WriteLine($"Classes         : {classCount}");
                writer.WriteLine($"Structs         : {structCount}");
                writer.WriteLine($"Enums           : {enumCount}");
                writer.WriteLine($"Interfaces      : {interfaceCount}");
                writer.WriteLine($"Delegates       : {delegateCount}");
                writer.WriteLine($"Total Methods   : {totalMethods}");
                writer.WriteLine($"Total Fields    : {totalFields}");
                writer.WriteLine($"Total Properties: {totalProperties}");
                writer.WriteLine("--------------------------------------------------------------------------\n");

                writer.WriteLine("NAMESPACES SUMMARY:");
                var namespaces = infos.GroupBy(i => i.Namespace).OrderByDescending(g => g.Count());
                foreach (var ns in namespaces)
                {
                    writer.WriteLine($"  - {ns.Key,-40} : {ns.Count()} types");
                }

                writer.WriteLine("\n--------------------------------------------------------------------------");
                writer.WriteLine("ALL DUMPED TYPE NAMES:");
                writer.WriteLine("--------------------------------------------------------------------------");
                foreach (var info in infos)
                {
                    writer.WriteLine($"[{info.Kind.ToUpperInvariant(),-9}] {info.FullName}");
                }
            }
        }

        private void WriteJsonMetadata(string filePath, List<TypeSignatureInfo> infos)
        {
            var sb = new StringBuilder();
            sb.AppendLine("[");
            for (int i = 0; i < infos.Count; i++)
            {
                var item = infos[i];
                sb.AppendLine("  {");
                sb.AppendLine($"    \"Namespace\": \"{EscapeJson(item.Namespace)}\",");
                sb.AppendLine($"    \"Name\": \"{EscapeJson(item.Name)}\",");
                sb.AppendLine($"    \"FullName\": \"{EscapeJson(item.FullName)}\",");
                sb.AppendLine($"    \"Kind\": \"{EscapeJson(item.Kind)}\",");
                sb.AppendLine($"    \"AccessModifiers\": \"{EscapeJson(item.AccessModifiers)}\",");
                sb.AppendLine($"    \"BaseType\": {(item.BaseType == null ? "null" : $"\"{EscapeJson(item.BaseType)}\"")},");
                sb.AppendLine($"    \"Interfaces\": [{string.Join(", ", item.Interfaces.Select(x => $"\"{EscapeJson(x)}\""))}],");
                sb.AppendLine($"    \"EnumMembers\": [{string.Join(", ", item.EnumMembers.Select(x => $"\"{EscapeJson(x)}\""))}],");
                sb.AppendLine($"    \"FieldsCount\": {item.Fields.Count},");
                sb.AppendLine($"    \"PropertiesCount\": {item.Properties.Count},");
                sb.AppendLine($"    \"MethodsCount\": {item.Methods.Count}");
                sb.Append("  }");
                if (i < infos.Count - 1) sb.AppendLine(",");
                else sb.AppendLine();
            }
            sb.AppendLine("]");
            File.WriteAllText(filePath, sb.ToString(), Encoding.UTF8);
        }

        private string EscapeJson(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new StringBuilder(s.Length);
            foreach (char c in s)
            {
                switch (c)
                {
                    case '\\': sb.Append("\\\\"); break;
                    case '"': sb.Append("\\\""); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20) sb.Append($"\\u{(int)c:x4}");
                        else sb.Append(c);
                        break;
                }
            }
            return sb.ToString();
        }
    }
}
