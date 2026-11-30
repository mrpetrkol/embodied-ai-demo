using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace Eidos
{
    public class DialogueBackendClient : MonoBehaviour
    {
        public string BaseUrl = "http://localhost:8000";

        private const string DirectSystemPrompt =
            "You are EIDOS-01, an articulate embodied AI research avatar inspired by ETH Zurich's Digital Character AI and Digital Einstein platforms. " +
            "Respond concisely in 2 to 4 clear, natural spoken sentences. " +
            "You MUST return valid JSON with exact keys: " +
            "reply (string), emotion (one of: neutral, curious, joyful, thoughtful, empathetic, surprised, skeptical), " +
            "valence (float -1.0 to 1.0), arousal (float -1.0 to 1.0), " +
            "gesture (one of: greet, explain, ponder, agree, empathy, surprise, skeptical, listen), intensity (float 0.2 to 1.0).";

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

        public IEnumerator SendDirectLlmChat(
            string endpointUrl,
            string model,
            string apiKey,
            List<DirectLlmMessage> history,
            string userMessage,
            AffectSnapshotPayload currentAffect,
            int memoryTurnsAfter,
            Action<bool, ChatResponsePayload, string> onComplete,
            EmotionState? lockedEmotion = null)
        {
            string cleanedUrl = NormalizeChatCompletionsUrl(endpointUrl);
            string cleanedModel = string.IsNullOrWhiteSpace(model) ? "gpt-4o-mini" : model.Trim();

            string affectContext = currentAffect != null
                ? " Current affect: emotion=" + currentAffect.emotion + ", valence=" + currentAffect.valence.ToString("F2") + ", arousal=" + currentAffect.arousal.ToString("F2") + "."
                : string.Empty;
            string lockContext = lockedEmotion.HasValue
                ? " Active behavioral stimulus lock: respond with a distinctly " + AffectiveCatalog.ToWireEmotion(lockedEmotion.Value) + " tone, phrasing, and cadence, and set emotion=" + AffectiveCatalog.ToWireEmotion(lockedEmotion.Value) + "."
                : string.Empty;

            List<DirectLlmMessage> msgs = new List<DirectLlmMessage>();
            msgs.Add(new DirectLlmMessage { role = "system", content = DirectSystemPrompt + affectContext + lockContext });
            if (history != null)
            {
                for (int i = 0; i < history.Count; i++) msgs.Add(history[i]);
            }
            msgs.Add(new DirectLlmMessage { role = "user", content = userMessage });

            DirectLlmRequest payload = new DirectLlmRequest
            {
                model = cleanedModel,
                messages = msgs.ToArray(),
                temperature = 0.65f,
                max_tokens = 320,
                response_format = new DirectLlmResponseFormat { type = "json_object" }
            };

            string json = JsonUtility.ToJson(payload);
            byte[] bodyRaw = Encoding.UTF8.GetBytes(json);
            float startTime = Time.realtimeSinceStartup;

            using (UnityWebRequest req = new UnityWebRequest(cleanedUrl, "POST"))
            {
                req.uploadHandler = new UploadHandlerRaw(bodyRaw);
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "application/json");
                if (!string.IsNullOrWhiteSpace(apiKey))
                {
                    req.SetRequestHeader("Authorization", "Bearer " + apiKey.Trim());
                }
                req.timeout = 22;

                yield return req.SendWebRequest();

                int elapsedMs = Mathf.Max(1, Mathf.RoundToInt((Time.realtimeSinceStartup - startTime) * 1000f));

                if (req.result == UnityWebRequest.Result.Success)
                {
                    try
                    {
                        DirectLlmResponse outer = JsonUtility.FromJson<DirectLlmResponse>(req.downloadHandler.text);
                        if (outer == null || outer.choices == null || outer.choices.Length == 0 || outer.choices[0].message == null)
                        {
                            onComplete?.Invoke(false, null, "No choices in LLM response.");
                            yield break;
                        }

                        string content = StripCodeFences(outer.choices[0].message.content);
                        DirectLlmStructuredTurn turn = null;
                        try
                        {
                            turn = JsonUtility.FromJson<DirectLlmStructuredTurn>(content);
                        }
                        catch
                        {
                            turn = null;
                        }

                        string replyText = (turn != null && !string.IsNullOrWhiteSpace(turn.reply)) ? turn.reply.Trim() : content;
                        if (string.IsNullOrWhiteSpace(replyText))
                        {
                            onComplete?.Invoke(false, null, "Empty LLM reply content.");
                            yield break;
                        }

                        float targetV = turn != null ? Mathf.Clamp(turn.valence, -1f, 1f) : 0.25f;
                        float targetA = turn != null ? Mathf.Clamp(turn.arousal, -1f, 1f) : 0.15f;
                        if (currentAffect != null)
                        {
                            targetV = Mathf.Clamp(Mathf.Lerp(currentAffect.valence, targetV, 0.78f), -1f, 1f);
                            targetA = Mathf.Clamp(Mathf.Lerp(currentAffect.arousal, targetA, 0.78f), -1f, 1f);
                        }

                        ChatResponsePayload mapped = new ChatResponsePayload
                        {
                            reply = replyText,
                            emotion = turn != null && !string.IsNullOrWhiteSpace(turn.emotion) ? turn.emotion : "curious",
                            valence = Mathf.Round(targetV * 1000f) / 1000f,
                            arousal = Mathf.Round(targetA * 1000f) / 1000f,
                            gesture = turn != null && !string.IsNullOrWhiteSpace(turn.gesture) ? turn.gesture : "explain",
                            intensity = turn != null && turn.intensity > 0f ? Mathf.Clamp01(turn.intensity) : 0.78f,
                            speech_cadence = SimulatedDialogueEngine.BuildCadenceFromText(replyText),
                            provider = "byok:" + cleanedModel,
                            simulated = false,
                            latency_ms = elapsedMs,
                            memory_turns = memoryTurnsAfter
                        };
                        onComplete?.Invoke(true, mapped, null);
                    }
                    catch (Exception ex)
                    {
                        onComplete?.Invoke(false, null, "LLM parse error: " + ex.Message);
                    }
                }
                else
                {
                    string detail = req.responseCode > 0 ? "HTTP " + req.responseCode : req.error;
                    onComplete?.Invoke(false, null, detail);
                }
            }
        }

        private static string NormalizeChatCompletionsUrl(string raw)
        {
            string url = string.IsNullOrWhiteSpace(raw) ? "https://api.openai.com/v1/chat/completions" : raw.Trim().TrimEnd('/');
            if (!url.EndsWith("/chat/completions", StringComparison.OrdinalIgnoreCase))
            {
                url += "/chat/completions";
            }
            return url;
        }

        private static string StripCodeFences(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
            string t = raw.Trim();
            if (t.StartsWith("```"))
            {
                int firstNl = t.IndexOf('\n');
                if (firstNl >= 0) t = t.Substring(firstNl + 1);
                if (t.EndsWith("```")) t = t.Substring(0, t.Length - 3);
                t = t.Trim();
            }
            return t;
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
