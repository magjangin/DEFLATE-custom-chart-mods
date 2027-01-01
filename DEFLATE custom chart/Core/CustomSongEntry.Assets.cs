using System;
using System.Collections;
using System.IO;
using MelonLoader;
using UnityEngine;
using UnityEngine.Networking;

namespace DEFLATE_custom_chart.Core
{
    public partial class CustomSongEntry
    {
        // =========================================================================
        // 에셋 로딩 (커버 PNG / BGM 오디오)
        // =========================================================================

        public Sprite LoadCoverSprite()
        {
            if (CoverSprite != null && CoverSprite.texture != null) return CoverSprite;
            CoverSprite = null;
            if (string.IsNullOrEmpty(CoverFilePath) || !File.Exists(CoverFilePath)) return null;

            Texture2D tex = null;
            try
            {
                byte[] fileData = TextDecoder.ReadAllBytesShared(CoverFilePath);
                // UI 전용 스프라이트라 밉맵이 필요 없다(밉맵을 만들면 메모리 +33%, 디코딩 시간도 늘어남).
                tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (ImageConversion.LoadImage(tex, fileData))
                {
                    tex.hideFlags |= HideFlags.DontUnloadUnusedAsset;
                    tex.filterMode = FilterMode.Bilinear;
                    tex.wrapMode = TextureWrapMode.Clamp;
                    // FullRect: 기본값(Tight)은 생성 시 알파를 훑어 윤곽 메시를 만든다 — 큰 커버에서 곡마다 메인 스레드 비용이 크고,
                    // 불투명한 자켓에는 결과가 사각형과 같다(UI Image·SpriteRenderer 모두 동일하게 보임).
                    CoverSprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
                    CoverSprite.hideFlags |= HideFlags.DontUnloadUnusedAsset;
                    CoverSprite.name = Path.GetFileNameWithoutExtension(CoverFilePath);
                    ModLog.Verbose($"[커스텀 곡] PNG 커버 로드: '{Meta.Title}' ({tex.width}x{tex.height})");
                    WarnIfCoverTooLarge(tex.width, tex.height);
                }
                else
                {
                    DestroyObjectSafely(tex, "로드 실패 커버 텍스처");
                }
            }
            catch (Exception ex)
            {
                if (tex != null && CoverSprite == null)
                {
                    DestroyObjectSafely(tex, "실패 커버 텍스처");
                }
                MelonLogger.Error($"[커스텀 곡] PNG 커버 로드 오류 ('{FolderName}'): {ex.Message}");
            }

            return CoverSprite;
        }

        /// <summary>커버는 곡 목록 주입 때 전 곡이 메모리에 올라가므로(RGBA32, 해제는 재스캔 때) 큰 이미지를 알린다.</summary>
        private const int CoverWarnPixels = 2048 * 2048;

        private void WarnIfCoverTooLarge(int width, int height)
        {
            long pixels = (long)width * height;
            if (pixels <= CoverWarnPixels) return;
            // 읽기 가능한 텍스처라 GPU 사본 + CPU 사본 = 픽셀당 약 8바이트
            long mb = pixels * 8 / (1024 * 1024);
            MelonLogger.Warning($"[커스텀 곡] '{FolderName}' 커버가 {width}x{height}로 큽니다(메모리 약 {mb}MB, 곡 목록 진입 때 디코딩 지연). 1024x1024 이하로 줄이는 것을 권장합니다.");
        }

        /// <summary>확장자 판정은 <see cref="SongAssetRules.GetAudioFormat"/>(BGM 선별과 같은 표)에 맡기고 Unity 열거형으로만 옮긴다.</summary>
        private static AudioType GetAudioType(string filePath)
        {
            if (string.IsNullOrEmpty(filePath)) return AudioType.UNKNOWN;
            switch (SongAssetRules.GetAudioFormat(Path.GetExtension(filePath)))
            {
                case SongAssetRules.AudioFormat.OggVorbis:
                    return AudioType.OGGVORBIS;
                case SongAssetRules.AudioFormat.Wav:
                    return AudioType.WAV;
                case SongAssetRules.AudioFormat.Mpeg:
                    return AudioType.MPEG;
                default:
                    return AudioType.UNKNOWN;
            }
        }

        private void InvokeFailedSafely(Action onFailed)
        {
            if (onFailed == null) return;
            try
            {
                onFailed();
            }
            catch (Exception ex)
            {
                ModLog.Debug($"[커스텀 곡] BGM 실패 콜백 예외 ('{Meta.Title}'): {ex.Message}");
            }
        }

        /// <param name="onFailed">BGM 파일이 없거나 로드에 실패해 <paramref name="onLoaded"/>가 불리지 않을 때 대신 호출됩니다.</param>
        public IEnumerator LoadBgmCoroutine(AudioSource targetAudioSource, bool forcePlay = true, Action<AudioClip> onLoaded = null, Action onFailed = null)
        {
            if (string.IsNullOrEmpty(BgmFilePath) || !File.Exists(BgmFilePath))
            {
                InvokeFailedSafely(onFailed);
                yield break;
            }

            if (BgmClip != null)
            {
                ApplyLoadedBgm(targetAudioSource, forcePlay, onLoaded, fromCache: true);
                yield break;
            }

            // 이미 다른 곳에서 로딩 중이면 그 결과를 기다렸다가 동일하게 적용/콜백한다. (고주사율 환경 대응 10초 + 3000프레임 가드)
            if (_isBgmLoading)
            {
                int waitGen = _loadGeneration;
                float startTime = Time.realtimeSinceStartup;
                int waitFrames = 0;
                while (_isBgmLoading && waitGen == _loadGeneration && (Time.realtimeSinceStartup - startTime) < 10.0f && waitFrames < 3000)
                {
                    waitFrames++;
                    yield return null;
                }
                if (waitGen != _loadGeneration)
                {
                    InvokeFailedSafely(onFailed);
                    yield break;
                }
                if (BgmClip != null) ApplyLoadedBgm(targetAudioSource, forcePlay, onLoaded, fromCache: true);
                else InvokeFailedSafely(onFailed);
                yield break;
            }

            _isBgmLoading = true;
            int currentGen = ++_loadGeneration;
            if (!TryStartBgmRequest(out UnityWebRequest www, out UnityWebRequestAsyncOperation requestOp))
            {
                if (currentGen == _loadGeneration) _isBgmLoading = false;
                InvokeFailedSafely(onFailed);
                yield break;
            }

            yield return requestOp;

            // 대기 중 ResetLoadedAssets()가 불렸으면 이전 세대 응답은 파기 (대기 중이던 콜백이 영구 대기하지 않도록 실패 통지)
            if (currentGen != _loadGeneration)
            {
                DisposeWebRequestSafely(www);
                InvokeFailedSafely(onFailed);
                yield break;
            }

            if (!AdoptLoadedBgm(www, currentGen, targetAudioSource, forcePlay, onLoaded)) InvokeFailedSafely(onFailed);
        }

        /// <summary>
        /// 끝난 요청의 클립을 이 곡의 BGM으로 삼는다. 콜백(<paramref name="onLoaded"/>)까지 전달됐거나 클립을 계속 쓰면 true,
        /// 호출부가 실패를 알려야 하면 false.
        /// </summary>
        private bool AdoptLoadedBgm(UnityWebRequest www, int generation, AudioSource targetAudioSource, bool forcePlay, Action<AudioClip> onLoaded)
        {
            bool loaded = false;
            bool onLoadedInvoked = false;
            AudioClip newClip = null;
            try
            {
                if (www.result != UnityWebRequest.Result.Success)
                {
                    MelonLogger.Error($"[커스텀 곡] BGM 비동기 로드 실패 ('{Meta.Title}'): {www.error}");
                }
                else if ((newClip = DownloadHandlerAudioClip.GetContent(www)) == null)
                {
                    MelonLogger.Error($"[커스텀 곡] BGM 클립 변환 실패 ('{Meta.Title}'): 요청은 성공했지만 AudioClip이 비어 있습니다.");
                }
                else
                {
                    newClip.hideFlags |= HideFlags.DontUnloadUnusedAsset;
                    newClip.name = Path.GetFileNameWithoutExtension(BgmFilePath);

                    DisposeBgmRequest();

                    _bgmRequest = www;
                    BgmClip = newClip;
                    loaded = true;

                    Action<AudioClip> trackedOnLoaded = onLoaded != null
                        ? clip => { onLoadedInvoked = true; onLoaded(clip); }
                        : null;
                    ApplyLoadedBgm(targetAudioSource, forcePlay, trackedOnLoaded, fromCache: false);
                }
            }
            catch (Exception ex)
            {
                MelonLogger.Error($"[커스텀 곡] BGM 후처리 예외 ('{Meta.Title}'): {ex.Message}");
                if (!onLoadedInvoked)
                {
                    loaded = false;
                }
            }
            finally
            {
                if (!loaded || generation != _loadGeneration)
                {
                    DiscardBgmRequest(www, newClip, keepClip: onLoadedInvoked, loaded);
                    loaded = false;
                }
                if (generation == _loadGeneration)
                {
                    _isBgmLoading = false;
                }
            }

            return loaded || onLoadedInvoked;
        }

        /// <summary>
        /// 쓰지 않게 된 요청과 클립을 정리한다. 성공한 스트리밍 클립은 요청의 버퍼를 쓰므로 클립과 수명을 같이한다.
        /// </summary>
        private void DiscardBgmRequest(UnityWebRequest www, AudioClip newClip, bool keepClip, bool loaded)
        {
            bool requestOwnedHere = ReferenceEquals(_bgmRequest, www);
            if (ReferenceEquals(BgmClip, newClip) && newClip != null)
            {
                BgmClip = null;
            }
            if (!keepClip && newClip != null)
            {
                DestroyObjectSafely(newClip, "실패 BGM 클립");
            }
            if (requestOwnedHere)
            {
                _bgmRequest = null;
            }
            if (!loaded || requestOwnedHere)
            {
                DisposeWebRequestSafely(www);
            }
        }

        /// <summary>BGM 파일을 스트리밍으로 읽는 요청을 만들어 보낸다. 실패하면 요청을 정리하고 false.</summary>
        private bool TryStartBgmRequest(out UnityWebRequest request, out UnityWebRequestAsyncOperation operation)
        {
            request = null;
            operation = null;
            try
            {
                request = UnityWebRequestMultimedia.GetAudioClip(BuildFileUri(BgmFilePath), GetAudioType(BgmFilePath))
                    ?? throw new InvalidOperationException("UnityWebRequestMultimedia.GetAudioClip returned null");
                if (request.downloadHandler as DownloadHandlerAudioClip is { } audioHandler)
                {
                    audioHandler.streamAudio = true;
                }

                operation = request.SendWebRequest()
                    ?? throw new InvalidOperationException("UnityWebRequest.SendWebRequest returned null");
                return true;
            }
            catch (Exception ex)
            {
                MelonLogger.Error($"[커스텀 곡] BGM 요청을 시작하지 못했습니다 ('{Meta.Title}'): {ex.Message}");
                DisposeWebRequestSafely(request);
                request = null;
                return false;
            }
        }

        private void ApplyLoadedBgm(AudioSource targetAudioSource, bool forcePlay, Action<AudioClip> onLoaded, bool fromCache)
        {
            if (BgmClip == null) return;

            HwaAssetManager.PlayClipOnSource(targetAudioSource, BgmClip, forcePlay);

            string tag = targetAudioSource == null && !forcePlay
                ? (fromCache ? "Custom BGM 캐시 확인" : "Custom BGM 사전 로드 완료")
                : (fromCache ? "캐시된 Custom BGM 즉시 적용" : "★ Custom BGM 주입 및 재생 성공 ★");
            ModLog.Verbose($"[커스텀 곡] {tag}: '{Meta.Title}' ➔ '{BgmClip.name}' ({BgmClip.length:F2}초)");

            if (onLoaded != null)
            {
                try
                {
                    onLoaded(BgmClip);
                }
                catch (Exception ex)
                {
                    MelonLogger.Error($"[커스텀 곡] BGM 로드 콜백 예외 ('{Meta.Title}'): {ex.Message}");
                }
            }
        }

        public void ResetLoadedAssets()
        {
            _loadGeneration++;
            if (CoverSprite != null)
            {
                Texture2D coverTex = null;
                try { coverTex = CoverSprite.texture; } catch { }
                DestroyObjectSafely(coverTex, "커버 텍스처");
                DestroyObjectSafely(CoverSprite, "커버 스프라이트");
                CoverSprite = null;
            }

            if (BgmClip != null)
            {
                DestroyObjectSafely(BgmClip, "BGM 클립");
                BgmClip = null;
            }

            DisposeBgmRequest();

            _isBgmLoading = false;
        }

        private void DestroyObjectSafely(UnityEngine.Object obj, string what)
        {
            if (obj == null) return;
            try { UnityEngine.Object.Destroy(obj); }
            catch (Exception ex) { ModLog.Debug($"[커스텀 곡] {what} 정리 생략 ({ex.GetType().Name})"); }
        }

        private static void DisposeWebRequestSafely(UnityWebRequest request)
        {
            if (request == null) return;
            try { request.Dispose(); }
            catch (Exception ex) { ModLog.Debug($"[커스텀 곡] BGM 요청 해제 생략 ({ex.GetType().Name})"); }
        }

        private void DisposeBgmRequest()
        {
            if (_bgmRequest == null) return;
            DisposeWebRequestSafely(_bgmRequest);
            _bgmRequest = null;
        }
    }
}
