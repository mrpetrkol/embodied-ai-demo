using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace Eidos
{
    public class DialogueBackendClient : MonoBehaviour
    {
        public string BaseUrl = "http://localhost:8000";

        public void SetBaseUrl(string url)
        {
            if (string.IsNullOrWhiteSpace(url)) return;
            BaseUrl = url.Trim().TrimEnd('/');
        }

        public IEnumerator CheckHealth(Action<bool, HealthResponsePayload, string> onComplete)
        {
            string url = BaseUrl + "/health";
            using (UnityWebRequest req = UnityWebRequest.Get(url))
            {
                req.timeout = 4;
                yield return req.SendWebRequest();

                if (req.result == UnityWebRequest.Result.Success)
                {
                    try
                    {
                        HealthResponsePayload payload = JsonUtility.FromJson<HealthResponsePayload>(req.downloadHandler.text);
                        onComplete?.Invoke(true, payload, null);
                    }
                    catch (Exception ex)
                    {
                        onComplete?.Invoke(false, null, "Malformed health JSON: " + ex.Message);
                    }
                }
                else
                {
                    onComplete?.Invoke(false, null, req.error);
                }
            }
        }

        public IEnumerator SendChat(
            ChatRequestPayload requestPayload,
            Action<bool, ChatResponsePayload, string> onComplete)
        {
            string url = BaseUrl + "/api/chat";
            string json = JsonUtility.ToJson(requestPayload);
            byte[] bodyRaw = Encoding.UTF8.GetBytes(json);

            float startTime = Time.realtimeSinceStartup;
            using (UnityWebRequest req = new UnityWebRequest(url, "POST"))
            {
                req.uploadHandler = new UploadHandlerRaw(bodyRaw);
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "application/json");
                req.timeout = 18;

                yield return req.SendWebRequest();

                int elapsedMs = Mathf.RoundToInt((Time.realtimeSinceStartup - startTime) * 1000f);

                if (req.result == UnityWebRequest.Result.Success)
                {
                    try
                    {
                        ChatResponsePayload parsed = JsonUtility.FromJson<ChatResponsePayload>(req.downloadHandler.text);
                        if (parsed == null || string.IsNullOrEmpty(parsed.reply))
                        {
                            onComplete?.Invoke(false, null, "Empty response payload from backend.");
                        }
                        else
                        {
                            if (parsed.latency_ms <= 0) parsed.latency_ms = elapsedMs;
                            onComplete?.Invoke(true, parsed, null);
                        }
                    }
                    catch (Exception ex)
                    {
                        onComplete?.Invoke(false, null, "Invalid response JSON: " + ex.Message);
                    }
                }
                else
                {
                    onComplete?.Invoke(false, null, req.error);
                }
            }
        }

        public IEnumerator ResetSession(string sessionId)
        {
            string url = BaseUrl + "/api/sessions/" + UnityWebRequest.EscapeURL(sessionId) + "/reset";
            using (UnityWebRequest req = new UnityWebRequest(url, "POST"))
            {
                req.uploadHandler = new UploadHandlerRaw(Array.Empty<byte>());
                req.downloadHandler = new DownloadHandlerBuffer();
                req.timeout = 3;
                yield return req.SendWebRequest();
            }
        }
    }
}
