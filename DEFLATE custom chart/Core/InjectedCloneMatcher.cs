using System;
using System.Collections.Generic;

namespace DEFLATE_custom_chart.Core
{
    /// <summary>
    /// 곡 목록에 이미 들어 있는 커스텀 사본을 hwa/ 곡과 짝짓는 규칙 (순수 .NET — 게임/Unity 타입 미참조, 단위 테스트 대상).
    /// <para>
    /// 사본 하나는 곡 하나하고만 짝짓습니다. 예전에는 제목+앨범으로 찾은 <b>첫 곡</b>만 봐서, 같은 제목·앨범의 곡이 둘 이상이면
    /// (같은 곡을 매퍼별·버전별 폴더로 나눠 둔 경우) 두 번째 사본이 이미 짝지은 첫 곡에 걸려 버려졌고, 두 번째 곡은 "아직 주입 안 됨"으로
    /// 남아 곡 목록이 다시 만들어질 때마다 사본이 하나씩 늘어났습니다(v1.1.74 수정).
    /// </para>
    /// </summary>
    public static class InjectedCloneMatcher
    {
        /// <summary>사본 GameObject 이름에 붙는 표식. 뒤에 곡 폴더 이름이 이어진다: <c>(원본 이름)_Custom_(폴더 이름)</c>.</summary>
        public const string CloneNameMarker = "_Custom_";

        private const string UnityCloneSuffix = "(Clone)";

        public static bool IsCloneName(string gameObjectName) =>
            gameObjectName != null && gameObjectName.IndexOf(CloneNameMarker, StringComparison.Ordinal) >= 0;

        public static string BuildCloneName(string sourceName, string folderName) => sourceName + CloneNameMarker + folderName;

        /// <summary>
        /// 사본 이름에서 곡 폴더 이름을 꺼냅니다. 표식이 없거나 뒤가 비면 null.
        /// 폴더 이름에도 표식이 들어 있을 수 있으므로 첫 표식을 기준으로 자르고, Unity가 다시 복제하며 붙인 <c>(Clone)</c>은 뗍니다.
        /// </summary>
        public static string FolderNameFromClone(string gameObjectName)
        {
            if (string.IsNullOrEmpty(gameObjectName)) return null;
            int marker = gameObjectName.IndexOf(CloneNameMarker, StringComparison.Ordinal);
            if (marker < 0) return null;
            string folder = gameObjectName.Substring(marker + CloneNameMarker.Length);
            while (folder.EndsWith(UnityCloneSuffix, StringComparison.Ordinal))
            {
                folder = folder.Substring(0, folder.Length - UnityCloneSuffix.Length);
            }
            return folder.Length == 0 ? null : folder;
        }

        /// <summary>
        /// 같은 제목의 곡들 중 이 사본의 곡을 고릅니다: 아직 짝짓지 않았고 앨범이 맞는 곡 가운데 폴더 이름까지 같은 곡 → 없으면 첫 곡.
        /// 사본의 앨범을 읽지 못했으면(빈 값) 앨범은 보지 않습니다. 남은 곡이 없으면 null.
        /// </summary>
        public static T Pick<T>(
            IReadOnlyList<T> sameTitle,
            string cloneAlbum,
            string cloneFolder,
            Func<T, string> albumOf,
            Func<T, string> folderOf,
            ISet<T> alreadyMatched) where T : class
        {
            if (sameTitle == null) return null;
            T first = null;
            for (int i = 0; i < sameTitle.Count; i++)
            {
                T candidate = sameTitle[i];
                if (candidate == null || (alreadyMatched != null && alreadyMatched.Contains(candidate))) continue;
                if (!string.IsNullOrEmpty(cloneAlbum) && albumOf != null &&
                    !string.Equals(albumOf(candidate), cloneAlbum, StringComparison.OrdinalIgnoreCase)) continue;
                if (cloneFolder != null && folderOf != null && string.Equals(folderOf(candidate), cloneFolder, StringComparison.OrdinalIgnoreCase)) return candidate;
                first ??= candidate;
            }
            return first;
        }
    }
}
