using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace DEFLATE_custom_chart.Core.Bms
{
    public partial class BmsParser
    {
        /// <summary>이보다 짧은 BGM 시작 지연은 알리지 않습니다(판정 오차보다 작음).</summary>
        private const double BgmStartToleranceSeconds = 0.010;

        /// <summary>
        /// 노트 채널에 놓인 BGM 오브젝트를 뺍니다. 2P 채널(<c>#00021:016</c>, <c>#WAV016 music.ogg</c>)을 BGM 자리로 쓰는 차트가 있는데,
        /// 2P를 노트로 받기 시작한 v1.1.8부터 0초 자리에 칠 수 없는 가짜 노트가 하나씩 생겼습니다(v1.1.77 수정, 실제 배포 곡에서 확인).
        /// <para>
        /// 오디오가 키음뿐인 폴더에서는 가장 큰 키음이 BGM으로 뽑힐 수 있으므로, 이름에 BGM 키워드(music/bgm…)가 없는 파일은
        /// 차트에 <b>한 번만</b> 나올 때만 BGM으로 봅니다 — 여러 번 쓰인 키음의 노트를 지우지 않기 위함입니다.
        /// 확장자는 비교하지 않습니다(BMS에는 <c>music.wav</c>, 폴더에는 <c>music.ogg</c>인 경우가 흔함).
        /// </para>
        /// <para>
        /// 게임은 BGM을 늘 0초부터 재생합니다. 차트가 BGM을 뒤(예: 1마디)에 놓았으면 노트가 그만큼 늦게 나오므로 시작 위치를 알려 줍니다(v1.1.78~).
        /// </para>
        /// </summary>
        private void HandleBgmObjects(BmsChart chart, List<(int Measure, string Line)> bgmChannelLines, double[] measureStartTicks, int noteWidth)
        {
            // 맥에서 압축한 곡은 폴더의 파일 이름이 자모 분리(NFD) 상태라, 차트(읽을 때 합쳐짐)와 같은 꼴로 맞춰 비교한다.
            string bgmStem = FileStem(TextNormalizer.Compose(BgmFileName));
            if (bgmStem.Length == 0) return;

            HashSet<string> bgmKeys = FindBgmWavKeys(chart.Header.WavTable, bgmStem);
            if (bgmKeys == null) return;

            double bgmStart = RemoveBgmNotesFromChart(chart, bgmKeys, bgmStem);
            bgmStart = FindEarliestBgmChannelTime(chart, bgmChannelLines, bgmKeys, measureStartTicks, noteWidth, bgmStart);

            if (bgmStart > BgmStartToleranceSeconds && double.IsFinite(bgmStart))
            {
                chart.Warnings.Add($"BGM({Path.GetFileName(BgmFileName.Trim().Replace('\\', '/'))})이 {bgmStart.ToString("F3", CultureInfo.InvariantCulture)}초에 놓여 있지만 게임은 곡을 0초부터 재생함 — 노트가 그만큼 늦게 나옴(BGM을 #000 마디 맨 앞에 두거나 노트를 앞당길 것)");
            }
        }

        private static double RemoveBgmNotesFromChart(BmsChart chart, HashSet<string> bgmKeys, string bgmStem)
        {
            double minNoteBgmStart = double.PositiveInfinity;
            int count = 0;
            foreach (var note in chart.Notes)
            {
                if (!bgmKeys.Contains(note.NoteValue)) continue;
                count++;
                minNoteBgmStart = Math.Min(minNoteBgmStart, note.TimeSeconds);
            }
            if (count == 1 || (count > 1 && SongAssetRules.HasBgmKeyword(bgmStem)))
            {
                chart.Notes.RemoveAll(n => bgmKeys.Contains(n.NoteValue));
                chart.BgmObjectCount = count;
                return minNoteBgmStart;
            }
            return double.PositiveInfinity;
        }

        private double FindEarliestBgmChannelTime(
            BmsChart chart,
            List<(int Measure, string Line)> bgmChannelLines,
            HashSet<string> bgmKeys,
            double[] measureStartTicks,
            int noteWidth,
            double initialStart)
        {
            double bgmStart = initialStart;
            if (bgmChannelLines == null || bgmChannelLines.Count == 0) return bgmStart;
            double? constantBpm = IsConstantBpmTimeline(chart.BpmEvents, out double cBpm) ? cBpm : (double?)null;
            foreach (var (measure, line) in bgmChannelLines)
            {
                double tick = FirstObjectTick(line, measure, bgmKeys, measureStartTicks, noteWidth);
                if (tick >= 0.0) bgmStart = Math.Min(bgmStart, CalculateTimeAtTickCore(tick, chart.BpmEvents, constantBpm));
            }
            return bgmStart;
        }

        private static bool IsBgmChannelLine(string line, out int measure)
        {
            measure = 0;
            return line.Length > 7 && line[6] == ':' && line[4] == '0' && line[5] == '1' && TryParse3Digits(line, 1, out measure);
        }

        /// <summary>01 채널 한 줄에서 주어진 번호가 처음 나오는 틱. 없으면 -1.</summary>
        private static double FirstObjectTick(string line, int measure, HashSet<string> keys, double[] measureStartTicks, int noteWidth)
        {
            ReadOnlySpan<char> data = line.AsSpan(7).Trim();
            if (data.Length == 0 || data.Length % noteWidth != 0 || measure + 1 >= measureStartTicks.Length) return -1.0;
            int objectCount = data.Length / noteWidth;
            for (int i = 0; i < objectCount; i++)
            {
                ReadOnlySpan<char> token = data.Slice(i * noteWidth, noteWidth);
                if (IsAllZerosSpan(token)) continue;
                if (!MatchesAnyKey(token, keys)) continue;
                double start = measureStartTicks[measure];
                return start + (measureStartTicks[measure + 1] - start) * i / objectCount;
            }
            return -1.0;
        }

        private static bool IsAllZerosSpan(ReadOnlySpan<char> token)
        {
            for (int i = 0; i < token.Length; i++)
            {
                if (token[i] != '0') return false;
            }
            return true;
        }

        private static bool MatchesAnyKey(ReadOnlySpan<char> token, HashSet<string> keys)
        {
            foreach (var key in keys)
            {
                if (token.Equals(key.AsSpan(), StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        private static HashSet<string> FindBgmWavKeys(Dictionary<string, string> wavTable, string bgmStem)
        {
            HashSet<string> bgmKeys = null;
            foreach (var kv in wavTable)
            {
                if (string.Equals(FileStem(TextNormalizer.Compose(kv.Value)), bgmStem, StringComparison.OrdinalIgnoreCase))
                {
                    (bgmKeys ??= new HashSet<string>(StringComparer.Ordinal)).Add(kv.Key);
                }
            }
            return bgmKeys;
        }

        private static string FileStem(string path)
        {
            return string.IsNullOrWhiteSpace(path) ? string.Empty : Path.GetFileNameWithoutExtension(path.Trim().Replace('\\', '/'));
        }
    }
}
