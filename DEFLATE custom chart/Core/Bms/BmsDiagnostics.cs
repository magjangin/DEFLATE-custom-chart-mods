using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace DEFLATE_custom_chart.Core.Bms
{
    /// <summary>
    /// 파싱 중 "읽었지만 쓰지 못한 것"을 모아 <see cref="BmsChart.Warnings"/>로 정리합니다 (순수 .NET, 단위 테스트 대상).
    /// <para>
    /// 예전에는 게임 레인이 없는 채널의 노트, 정의가 없는 #BPMxx/#STOPxx 번호, 읽을 수 없는 마디 배율이 모두 조용히 사라져,
    /// 노트가 비거나 싱크가 밀려도 로그만으로는 원인을 알 수 없었습니다(v1.1.78~). 종류마다 한 줄로 묶어 로그가 길어지지 않게 합니다.
    /// </para>
    /// </summary>
    internal sealed class BmsDiagnostics
    {
        private const int MaxKeysShown = 5;

        private readonly SortedDictionary<string, int> _ignoredNoteChannels = new SortedDictionary<string, int>(StringComparer.Ordinal);
        private readonly SortedDictionary<string, int> _undefinedBpm = new SortedDictionary<string, int>(StringComparer.Ordinal);
        private readonly SortedDictionary<string, int> _undefinedStop = new SortedDictionary<string, int>(StringComparer.Ordinal);
        private readonly List<string> _badMeasureLengths = new List<string>();

        /// <summary>파일에 적힌 <c>#BPMxx</c>/<c>#STOPxx</c> 이름의 글자 수(2·3). 08/09 줄을 몇 글자씩 끊을지 정할 때 쓴다.</summary>
        public HashSet<int> BpmKeyWidths { get; } = new HashSet<int>();
        public HashSet<int> StopKeyWidths { get; } = new HashSet<int>();

        /// <summary>
        /// <c>#STOPxx</c> 줄은 있지만 값이 0이거나 읽을 수 없어 쓰지 않는 번호. 정의가 아예 없는 번호와 달리
        /// 번호 자체를 16진 정지값으로 읽으면 안 된다(<c>#STOPFF 0</c>이 255/192마디 정지가 되던 문제).
        /// </summary>
        public HashSet<string> IgnoredStopKeys { get; } = new HashSet<string>(StringComparer.Ordinal);

        /// <summary><c>#BPM</c> 헤더를 읽었는지. <see cref="BadInitialBpm"/>은 읽지 못한 값(없으면 null).</summary>
        public bool SawInitialBpm { get; set; }
        public string BadInitialBpm { get; set; }

        /// <summary>노트를 놓는 채널(1P/2P 단타·롱노트)이지만 DEFLATE에 레인이 없는 채널인지. 투명 노트(3x/4x)·지뢰(Dx/Ex)는 원래 치는 노트가 아니므로 제외.</summary>
        public static bool IsUnsupportedNoteChannel(string channel)
        {
            if (channel == null || channel.Length != 2 || BmsLaneMapper.IsNoteChannel(channel)) return false;
            char side = channel[0], key = channel[1];
            return (side == '1' || side == '2' || side == '5' || side == '6') && key >= '1' && key <= '9';
        }

        public void AddIgnoredNotes(string channel, string line, int dataStart, int noteWidth)
        {
            int count = CountObjects(line, dataStart, noteWidth);
            if (count > 0) Add(_ignoredNoteChannels, channel, count);
        }

        public void AddUndefinedBpm(string key) => Add(_undefinedBpm, key, 1);

        public void AddUndefinedStop(string key) => Add(_undefinedStop, key, 1);

        public void AddBadMeasureLength(int measure, string data) =>
            _badMeasureLengths.Add($"#{measure.ToString("D3", CultureInfo.InvariantCulture)}02:{data}");

        /// <summary>데이터 부분에서 빈칸(00/000)이 아닌 오브젝트 수.</summary>
        internal static int CountObjects(string line, int start, int width)
        {
            if (string.IsNullOrEmpty(line) || width <= 0 || start < 0) return 0;
            while (start < line.Length && char.IsWhiteSpace(line[start])) start++;
            int count = 0;
            for (int i = start; i + width <= line.Length; i += width)
            {
                for (int j = 0; j < width; j++)
                {
                    if (line[i + j] != '0') { count++; break; }
                }
            }
            return count;
        }

        public void AppendTo(BmsChart chart)
        {
            var warnings = chart.Warnings;
            if (!SawInitialBpm && !HasBpmAtStart(chart))
            {
                string reason = BadInitialBpm != null ? $"#BPM 값 '{BadInitialBpm}'을 읽을 수 없어" : "#BPM이 없어";
                warnings.Add($"{reason} {chart.Header.InitialBpm.ToString(CultureInfo.InvariantCulture)} BPM으로 계산함 (싱크가 맞지 않을 수 있음)");
            }
            if (_ignoredNoteChannels.Count > 0)
            {
                warnings.Add($"게임에 레인이 없는 채널의 노트 {Total(_ignoredNoteChannels)}개를 버림 (채널 {Describe(_ignoredNoteChannels)}) — 쓸 수 있는 채널은 16·11·12·13·14와 그 2P/롱노트 채널뿐");
            }
            if (_undefinedBpm.Count > 0)
            {
                warnings.Add($"#BPM 정의가 없는 변속 {Total(_undefinedBpm)}개를 무시함 (번호 {Describe(_undefinedBpm)}) — 그 뒤 노트의 싱크가 밀릴 수 있음");
            }
            if (_undefinedStop.Count > 0)
            {
                warnings.Add($"#STOP 정의가 없는 정지 {Total(_undefinedStop)}개는 번호를 16진 길이로 읽거나 무시함 (번호 {Describe(_undefinedStop)})");
            }
            if (_badMeasureLengths.Count > 0)
            {
                warnings.Add($"마디 배율 {_badMeasureLengths.Count}개를 읽을 수 없어 1배로 둠 ({JoinLimited(_badMeasureLengths)})");
            }
            if (chart.Header.LnType != 1)
            {
                warnings.Add($"#LNTYPE {chart.Header.LnType}은 지원하지 않아 1(시작·끝 짝짓기)로 읽음");
            }
        }

        // 03/08 채널이 0틱에서 BPM을 정하면 헤더가 없어도 계산은 맞다(첫 이벤트는 항상 헤더 BPM이므로 그 뒤를 본다).
        private static bool HasBpmAtStart(BmsChart chart) => chart.BpmEvents.Count > 1 && chart.BpmEvents[1].Tick <= 0.0;

        private static void Add(SortedDictionary<string, int> counts, string key, int amount)
        {
            counts.TryGetValue(key, out int current);
            counts[key] = current + amount;
        }

        private static int Total(SortedDictionary<string, int> counts)
        {
            int total = 0;
            foreach (int value in counts.Values) total += value;
            return total;
        }

        private static string Describe(SortedDictionary<string, int> counts)
        {
            var sb = new StringBuilder();
            int shown = 0;
            foreach (var kv in counts)
            {
                if (shown >= MaxKeysShown) break;
                if (shown > 0) sb.Append(", ");
                sb.Append(kv.Key).Append(": ").Append(kv.Value.ToString(CultureInfo.InvariantCulture)).Append("개");
                shown++;
            }
            if (counts.Count > MaxKeysShown) sb.Append(" 외 ").Append((counts.Count - MaxKeysShown).ToString(CultureInfo.InvariantCulture)).Append("종");
            return sb.ToString();
        }

        private static string JoinLimited(List<string> items)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < items.Count && i < MaxKeysShown; i++)
            {
                if (i > 0) sb.Append(", ");
                sb.Append(items[i]);
            }
            // 항목 하나가 마디 줄 하나라 '종'(종류, Describe의 채널·번호 묶음)이 아니라 '개'로 센다.
            if (items.Count > MaxKeysShown) sb.Append(" 외 ").Append((items.Count - MaxKeysShown).ToString(CultureInfo.InvariantCulture)).Append('개');
            return sb.ToString();
        }
    }
}
