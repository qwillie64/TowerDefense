using System;
using System.Collections;
using System.IO;
using UnityEngine;
#if UNITY_WEBGL && !UNITY_EDITOR
using UnityEngine.Networking;
#endif

namespace CyberWizard.Infrastructure
{
    /// <summary>
    /// 讀取 StreamingAssets 底下的文字檔（例如劇情 JSON）。
    /// WebGL 輸出時 StreamingAssets 是伺服器上的網址，改用 UnityWebRequest；本地執行檔與編輯器直接讀檔（同步完成，不會 yield）。
    /// 與 LevelScheduleLoader 相同的讀取方式，但只回傳文字，由呼叫端自行解析。
    /// </summary>
    public static class StreamingAssetsText
    {
        /// <summary>onCompleted 的參數：成功時為 (文字, 空字串)，失敗時為 (null, 錯誤訊息)。</summary>
        public static IEnumerator Load(string relativePath, Action<string, string> onCompleted)
        {
            if (onCompleted == null)
            {
                throw new ArgumentNullException(nameof(onCompleted));
            }

#if UNITY_WEBGL && !UNITY_EDITOR
            return LoadWithWebRequest(LevelScheduleLoader.BuildUri(relativePath), onCompleted);
#else
            return LoadFromFile(relativePath, onCompleted);
#endif
        }

        private static IEnumerator LoadFromFile(string relativePath, Action<string, string> onCompleted)
        {
            if (string.IsNullOrWhiteSpace(relativePath))
            {
                onCompleted(null, "StreamingAssets 路徑不可為空。");
                yield break;
            }

            var fullPath = Path.Combine(Application.streamingAssetsPath, relativePath);
            if (!File.Exists(fullPath))
            {
                onCompleted(null, $"找不到檔案：{fullPath}");
                yield break;
            }

            string text;
            try
            {
                text = File.ReadAllText(fullPath);
            }
            catch (Exception exception)
            {
                onCompleted(null, $"讀取 {fullPath} 失敗：{exception.Message}");
                yield break;
            }

            onCompleted(text, string.Empty);
        }

        // 只有 WebGL 執行檔使用；其他平台不編譯，避免未使用的程式碼。
#if UNITY_WEBGL && !UNITY_EDITOR
        private static IEnumerator LoadWithWebRequest(string uri, Action<string, string> onCompleted)
        {
            using (var request = UnityWebRequest.Get(uri))
            {
                yield return request.SendWebRequest();
                if (request.result != UnityWebRequest.Result.Success)
                {
                    onCompleted(null, $"讀取 {uri} 失敗：{request.error}");
                    yield break;
                }

                onCompleted(request.downloadHandler.text, string.Empty);
            }
        }
#endif
    }
}
