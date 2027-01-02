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
                WriteSection(writer, "Fields", info.Fields, trailingBlankLine: true);
                WriteSection(writer, "Properties", info.Properties, trailingBlankLine: true);
                WriteSection(writer, "Events", info.Events, trailingBlankLine: true);
                WriteSection(writer, "Constructors", info.Constructors, trailingBlankLine: true);
                WriteSection(writer, "Methods", info.Methods, trailingBlankLine: false);
            }

            writer.WriteLine(trailingBlankLine ? "    }\n" : "    }");
        }

        private static void WriteSection(StreamWriter writer, string title, List<string> lines, bool trailingBlankLine)
        {
            if (lines.Count == 0) return;
            writer.WriteLine($"        // {title}");
            for (int i = 0; i < lines.Count; i++) writer.WriteLine($"        {lines[i]}");
            if (trailingBlankLine) writer.WriteLine();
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

        private static bool IsInvalidFileNameChar(char c) =>
            c < 0x20 || c is '<' or '>' or ':' or '"' or '/' or '\\' or '|' or '?' or '*' || InvalidFileNameChars.Contains(c);

        private string SanitizeFileName(string fileName)
        {
            if (string.IsNullOrEmpty(fileName)) return "_";
            var sb = new StringBuilder(fileName.Length);
            foreach (char c in fileName)
            {
                sb.Append(IsInvalidFileNameChar(c) ? '_' : c);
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

                var groups = infos.GroupBy(i => i.Namespace).OrderBy(g => g.Key, StringComparer.Ordinal);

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
                var nsCounts = new Dictionary<string, int>(StringComparer.Ordinal);
                for (int i = 0; i < infos.Count; i++)
                {
                    string ns = infos[i].Namespace;
                    nsCounts[ns] = nsCounts.TryGetValue(ns, out int c) ? c + 1 : 1;
                }
                foreach (var ns in nsCounts.OrderByDescending(g => g.Value).ThenBy(g => g.Key, StringComparer.Ordinal))
                {
                    writer.WriteLine($"  - {ns.Key,-40} : {ns.Value} types");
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

        private void AppendJsonStringArray(StringBuilder sb, List<string> items)
        {
            sb.Append('[');
            for (int i = 0; i < items.Count; i++)
            {
                if (i > 0) sb.Append(", ");
                sb.Append('"').Append(EscapeJson(items[i])).Append('"');
            }
            sb.Append(']');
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
                sb.Append("    \"Interfaces\": ");
                AppendJsonStringArray(sb, item.Interfaces);
                sb.AppendLine(",");
                sb.Append("    \"EnumMembers\": ");
                AppendJsonStringArray(sb, item.EnumMembers);
                sb.AppendLine(",");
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
