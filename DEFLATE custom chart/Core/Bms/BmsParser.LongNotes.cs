using System;
using System.Collections.Generic;
using System.Globalization;

namespace DEFLATE_custom_chart.Core.Bms
{
    public partial class BmsParser
    {
        // 같은 분수 위치를 다른 분해능(1/2, 2/4)으로 적어도 같은 자리로 본다.
        private const double SameTickTolerance = 1e-6;

        /// <summary>
        /// 같은 채널·같은 자리·같은 번호의 오브젝트를 하나로 줄입니다(호출 시점에 (Tick, Channel) 순 정렬).
        /// 번호가 다르면 건드리지 않습니다: 한 롱노트의 끝과 다음 롱노트의 시작이 같은 자리에 놓인 차트가 있을 수 있습니다.
        /// </summary>
        private static void RemoveRepeatedObjects(BmsChart chart, List<BmsNote> removed)
        {
            HashSet<BmsNote> toRemove = null;
            var notes = chart.Notes;
            for (int i = 1; i < notes.Count; i++)
            {
                for (int j = i - 1; j >= 0 && notes[i].Tick - notes[j].Tick < SameTickTolerance; j--)
                {
                    if (notes[i].Channel != notes[j].Channel || notes[i].NoteValue != notes[j].NoteValue) continue;
                    (toRemove ??= new HashSet<BmsNote>()).Add(notes[i]);
                    removed.Add(notes[i]);
                    break;
                }
            }
            if (toRemove != null) notes.RemoveAll(n => toRemove.Contains(n));
        }

        /// <summary>
        /// 같은 게임 레인의 같은 자리에 겹친 노트를 하나만 남깁니다. 레인 하나는 키 하나라 겹친 둘을 모두 칠 방법이 없어,
        /// 그대로 주입하면 반드시 미스가 하나 생깁니다. 롱노트를 우선하고, 둘 다 롱노트면 더 긴 쪽을 남깁니다(v1.1.79).
        /// </summary>
        private static void MergeOverlappingNotes(BmsChart chart, List<BmsNote> removed)
        {
            HashSet<BmsNote> toRemove = null;
            var lastByLane = new Dictionary<string, BmsNote>(StringComparer.OrdinalIgnoreCase);
            foreach (var note in chart.Notes)
            {
                string lane = BmsLaneMapper.ResolveNoteLane(note);
                if (string.IsNullOrEmpty(lane)) continue;
                if (!lastByLane.TryGetValue(lane, out var kept) || note.Tick - kept.Tick >= SameTickTolerance)
                {
                    lastByLane[lane] = note;
                    continue;
                }

                bool preferNew = note.IsLongNote && (!kept.IsLongNote || note.LongNoteEndTick > kept.LongNoteEndTick);
                BmsNote loser = preferNew ? kept : note;
                if (preferNew) lastByLane[lane] = note;
                (toRemove ??= new HashSet<BmsNote>()).Add(loser);
                removed.Add(loser);
            }
            if (toRemove != null) chart.Notes.RemoveAll(n => toRemove.Contains(n));

            if (removed.Count == 0) return;
            chart.OverlappingNoteCount = removed.Count;
            BmsNote first = removed[0];
            foreach (var note in removed)
            {
                if (note.Tick < first.Tick) first = note;
            }
            chart.Warnings.Add($"같은 레인 같은 자리에 겹친 노트 {removed.Count}개를 뺌 (처음: {first.Measure.ToString(CultureInfo.InvariantCulture)}마디 {first.Channel}채널, {first.TimeSeconds.ToString("F3", CultureInfo.InvariantCulture)}초)");
        }

        private static Dictionary<string, List<BmsNote>> GroupSortedNotesByChannel(List<BmsNote> sortedNotes)
        {
            var grouped = new Dictionary<string, List<BmsNote>>(StringComparer.OrdinalIgnoreCase);
            foreach (var note in sortedNotes)
            {
                if (!grouped.TryGetValue(note.Channel, out var list))
                {
                    list = new List<BmsNote>();
                    grouped[note.Channel] = list;
                }
                list.Add(note);
            }
            return grouped;
        }

        private static Dictionary<string, List<BmsNote>> GroupSortedNotesByResolvedLane(List<BmsNote> sortedNotes)
        {
            var grouped = new Dictionary<string, List<BmsNote>>(StringComparer.OrdinalIgnoreCase);
            foreach (var note in sortedNotes)
            {
                string lane = BmsLaneMapper.ResolveNoteLane(note);
                if (string.IsNullOrEmpty(lane)) continue;
                if (!grouped.TryGetValue(lane, out var list))
                {
                    list = new List<BmsNote>();
                    grouped[lane] = list;
                }
                list.Add(note);
            }
            return grouped;
        }

        /// <summary>
        /// 표준 BMS 롱노트 채널(5x / 6x)의 노트들을 Tick 순으로 2개씩 짝지어(Head ~ Tail) 롱노트로 변환합니다.
        /// (호출 시점에 chart.Notes는 이미 Tick 순으로 정렬되어 있어야 합니다.)
        /// </summary>
        private void PairLongNotesFromLnChannels(BmsChart chart)
        {
            if (chart.Notes.Count == 0) return;

            bool hasLnChannel = false;
            foreach (var note in chart.Notes)
            {
                if (BmsLaneMapper.IsLnChannel(note.Channel))
                {
                    hasLnChannel = true;
                    break;
                }
            }
            if (!hasLnChannel) return;

            HashSet<BmsNote> toRemove = null;
            var notesByChannel = GroupSortedNotesByChannel(chart.Notes);
            int paired = 0, orphan = 0;

            foreach (var kvp in notesByChannel)
            {
                string channel = kvp.Key;
                if (!BmsLaneMapper.IsLnChannel(channel)) continue;

                var ordered = kvp.Value;
                for (int i = 0; i < ordered.Count; i += 2)
                {
                    var head = ordered[i];
                    if (i + 1 < ordered.Count)
                    {
                        var tail = ordered[i + 1];
                        if (tail.Tick <= head.Tick)
                        {
                            head.IsLongNote = false;
                            (toRemove ??= new HashSet<BmsNote>()).Add(tail);
                            orphan++;
                        }
                        else
                        {
                            head.IsLongNote = true;
                            head.LongNoteEndTick = tail.Tick;
                            head.LongNoteEndTimeSeconds = tail.TimeSeconds;
                            head.LongNoteEndSamplePosition = tail.SamplePosition;
                            (toRemove ??= new HashSet<BmsNote>()).Add(tail);
                            paired++;
                        }
                    }
                    else
                    {
                        head.IsLongNote = false;
                        orphan++;
                    }
                }
            }

            if (toRemove != null && toRemove.Count > 0)
            {
                chart.Notes.RemoveAll(n => toRemove.Contains(n));
            }

            chart.HoldPairedCount += paired;
            chart.HoldOrphanHeadCount += orphan;
        }

        /// <summary>
        /// #LNOBJ로 지정된 롱노트 종단 오브젝트의 Head-Tail 짝을 맞춰 롱노트 종단 정보를 갱신합니다.
        /// (호출 시점에 chart.Notes는 이미 Tick 순으로 정렬되어 있어야 합니다.)
        /// </summary>
        private void PairLongNotes(BmsChart chart)
        {
            string lnObjKey = chart.Header.LnObj;
            if (string.IsNullOrEmpty(lnObjKey) || chart.Notes.Count == 0) return;

            bool hasLnObj = false;
            foreach (var note in chart.Notes)
            {
                if (note.NoteValue == lnObjKey && !BmsLaneMapper.IsLnChannel(note.Channel))
                {
                    hasLnObj = true;
                    break;
                }
            }
            if (!hasLnObj) return;

            HashSet<BmsNote> toRemove = null;
            var notesByChannel = GroupSortedNotesByChannel(chart.Notes);
            int paired = 0, orphanTails = 0;

            foreach (var kvp in notesByChannel)
            {
                // 5x/6x LN 채널에서 이미 페어링된 Head가 우연히 #LNOBJ와 같은 NoteValue를 써도 고아 Tail로 삭제하지 않는다.
                if (BmsLaneMapper.IsLnChannel(kvp.Key)) continue;

                var orderedNotes = kvp.Value;
                for (int i = 0; i < orderedNotes.Count; i++)
                {
                    var tail = orderedNotes[i];
                    if (tail.NoteValue != lnObjKey) continue;

                    // Tail 전용 LNOBJ 개체는 항상 단타로 남기지 않고 제거한다.
                    (toRemove ??= new HashSet<BmsNote>()).Add(tail);

                    // 바로 앞 노트가 없거나 이미 Tail로 소비되었거나 이미 롱노트인 경우 고아 Tail로 처리한다.
                    if (i == 0 || toRemove.Contains(orderedNotes[i - 1]) || orderedNotes[i - 1].IsLongNote || tail.Tick <= orderedNotes[i - 1].Tick)
                    {
                        orphanTails++;
                        continue;
                    }

                    var head = orderedNotes[i - 1];
                    head.IsLongNote = true;
                    head.LongNoteEndTick = tail.Tick;
                    head.LongNoteEndTimeSeconds = tail.TimeSeconds;
                    head.LongNoteEndSamplePosition = tail.SamplePosition;
                    paired++;
                }
            }

            if (toRemove != null && toRemove.Count > 0)
            {
                chart.Notes.RemoveAll(n => toRemove.Contains(n));
            }

            chart.HoldPairedCount += paired;
            chart.HoldOrphanTailCount += orphanTails;
        }

        // =====================================================================
        // 키음 이름 기반 홀드 시작/끝 매칭
        // =====================================================================

        // "hold 시작"처럼 영문·한글을 섞은 이름은 STARGAZER 차트의 표기다. 차트를 옮겨 와도 롱노트로 읽는다(커스텀 모드 네 곳이 같은 이름을 받는다).
        private static readonly string[] HoldStartKeywords = { "홀드 시작", "홀드시작", "hold 시작", "hold시작", "hold_시작", "hold start", "holdstart", "hold_start", "ln start", "lnstart" };
        private static readonly string[] HoldEndKeywords = { "홀드 끝", "홀드끝", "hold 끝", "hold끝", "hold_끝", "hold end", "holdend", "hold_end", "ln end", "lnend" };

        private static bool ContainsAny(string text, string[] keywords)
        {
            foreach (var kw in keywords)
            {
                if (text.IndexOf(kw, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            }
            return false;
        }

        /// <summary>
        /// #WAV 키음 파일명이 "홀드 시작" / "홀드 끝"인 노트를 Head / Tail로 보고 짝을 맞춥니다.
        /// (호출 시점에 chart.Notes는 이미 Tick 순으로 정렬되어 있어야 합니다.)
        ///
        /// 매칭 규칙 (GRC2 <c>HoldNoteProcessor.MatchHoldNotes</c> / sxtg2 <c>CalculateHoldNoteLengths</c>와 동일):
        ///   - 레인(<see cref="BmsNote.ResolvedLane"/>)이 같고, Head보다 뒤에 있는 Tail 중 **가장 가까운 것** 하나와 짝
        ///   - 한 번 소비된 Tail은 다른 Head가 다시 가져가지 못함
        ///   - 짝이 맞은 Tail은 차트에서 제거 (안 그러면 홀드 끝 지점에 유령 단타가 하나 더 생김)
        ///   - 짝을 못 찾은 Head는 단타로 강등, 고아 Tail은 제거
        /// </summary>
        private void PairHoldNotesByKeysound(BmsChart chart)
        {
            var wavTable = chart.Header.WavTable;
            if (wavTable.Count == 0 || chart.Notes.Count == 0) return;

            // 0. #WAV 테이블 단위로 홀드 시작(1)/끝(2) 여부를 1회 사전 분류 (노트 수천 개마다 14개 키워드 IndexOf 스캔 제거)
            Dictionary<string, byte> wavHoldKinds = null;
            foreach (var kv in wavTable)
            {
                if (string.IsNullOrEmpty(kv.Value)) continue;
                if (ContainsAny(kv.Value, HoldEndKeywords))
                {
                    (wavHoldKinds ??= new Dictionary<string, byte>(StringComparer.Ordinal))[kv.Key] = 2;
                }
                else if (ContainsAny(kv.Value, HoldStartKeywords))
                {
                    (wavHoldKinds ??= new Dictionary<string, byte>(StringComparer.Ordinal))[kv.Key] = 1;
                }
            }

            // 1. 키음 파일명 매핑 및 Head / Tail 분류
            int startCount = 0, endCount = 0;
            foreach (var note in chart.Notes)
            {
                if (string.IsNullOrEmpty(note.NoteValue)) continue;
                if (!wavTable.TryGetValue(note.NoteValue, out string wavFile) || string.IsNullOrEmpty(wavFile)) continue;

                note.KeysoundFile = wavFile;

                if (wavHoldKinds == null || note.IsLongNote) continue; // 이미 5x/6x LN 또는 #LNOBJ로 확정된 롱노트는 키음 Tail로 소비하지 않는다.
                if (wavHoldKinds.TryGetValue(note.NoteValue, out byte holdKind))
                {
                    if (holdKind == 2) { note.IsHoldEnd = true; endCount++; }
                    else if (holdKind == 1) { note.IsHoldStart = true; startCount++; }
                }
            }

            if (startCount == 0 && endCount == 0) return;

            // 2. 게임 레인(ResolvedLane)별로 Head ➔ 가장 가까운 Tail 매칭 (chart.Notes는 이미 Tick 순)
            var consumedTails = new HashSet<BmsNote>();
            HashSet<BmsNote> toRemove = null;
            int paired = 0, orphanHeads = 0, orphanTails = 0;

            foreach (var ordered in GroupSortedNotesByResolvedLane(chart.Notes).Values)
            {
                int tailSearchIdx = 0;

                for (int i = 0; i < ordered.Count; i++)
                {
                    var head = ordered[i];
                    if (!head.IsHoldStart) continue;

                    // 이미 LN 채널 / #LNOBJ 로 짝이 맞은 노트는 그대로 둔다.
                    if (head.LongNoteEndSamplePosition > head.SamplePosition) continue;

                    if (tailSearchIdx <= i) tailSearchIdx = i + 1;

                    BmsNote tail = null;
                    while (tailSearchIdx < ordered.Count)
                    {
                        var candidate = ordered[tailSearchIdx];
                        if (!candidate.IsHoldEnd || candidate.IsLongNote || consumedTails.Contains(candidate) || candidate.Tick <= head.Tick)
                        {
                            tailSearchIdx++;
                            continue;
                        }
                        tail = candidate; // ordered 정렬이므로 첫 후보가 가장 가까운 Tail
                        tailSearchIdx++;
                        break;
                    }

                    if (tail == null)
                    {
                        head.IsLongNote = false;
                        orphanHeads++;
                        continue;
                    }

                    consumedTails.Add(tail);
                    (toRemove ??= new HashSet<BmsNote>()).Add(tail);

                    head.IsLongNote = true;
                    head.LongNoteEndTick = tail.Tick;
                    head.LongNoteEndTimeSeconds = tail.TimeSeconds;
                    head.LongNoteEndSamplePosition = tail.SamplePosition;
                    paired++;
                }

                // 짝 없는 Tail은 남겨두면 단타로 스폰되므로 제거한다.
                foreach (var note in ordered)
                {
                    if (note.IsHoldEnd && !consumedTails.Contains(note))
                    {
                        (toRemove ??= new HashSet<BmsNote>()).Add(note);
                        orphanTails++;
                    }
                }
            }

            if (toRemove != null && toRemove.Count > 0)
            {
                chart.Notes.RemoveAll(n => toRemove.Contains(n));
            }

            chart.HoldPairedCount += paired;
            chart.HoldOrphanHeadCount += orphanHeads;
            chart.HoldOrphanTailCount += orphanTails;
        }

        /// <summary>
        /// 짝을 못 찾아 종단 정보가 없는 롱노트(LN 채널 홀수 개 등)를 단타로 강등시킵니다.
        /// (EndSample이 0으로 남아 StartSample보다 앞서는 노트가 주입되는 것을 방지)
        /// </summary>
        private void SanitizeUnpairedLongNotes(BmsChart chart)
        {
            foreach (var note in chart.Notes)
            {
                if (!note.IsLongNote) continue;
                if (note.LongNoteEndSamplePosition > note.SamplePosition) continue;

                note.IsLongNote = false;
                note.LongNoteEndTick = 0;
                note.LongNoteEndTimeSeconds = 0;
                note.LongNoteEndSamplePosition = 0;
            }
        }
    }
}
