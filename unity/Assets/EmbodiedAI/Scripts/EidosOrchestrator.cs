using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Eidos
{
    public class EidosOrchestrator : MonoBehaviour
    {
        public AffectiveStateMachine StateMachine;
        public StudioStageController StageController;
        public EidosHudController Hud;
        public DialogueBackendClient BackendClient;
        public WebVoiceBridge VoiceBridge;
        public WebDomBridge DomBridge;

        private readonly SimulatedDialogueEngine localEngine = new SimulatedDialogueEngine();
        private readonly List<DirectLlmMessage> byokHistory = new List<DirectLlmMessage>();
        private string sessionId;
        private TransportMode transportMode = TransportMode.LocalDemo;
        private string byokEndpoint = "https://api.openai.com/v1/chat/completions";
        private string byokModel = "gpt-4o-mini";
        private string byokApiKey = string.Empty;
        private bool turnInFlight = false;
        private int lastLatencyMs = 0;
        private bool externalSpeechDone = true;
        private bool isSpeakingTurn = false;
        private bool stimulusLocked = false;
        private EmotionState lockedEmotion = EmotionState.Curious;
        private GestureType lockedGesture = GestureType.None;
        private string activeFullText = string.Empty;
        private int activeRevealedChars = 0;
        private float activeValence = 0.2f;
        private float activeArousal = 0.1f;
        private Coroutine activeTurnRoutine;

        private void Start()
        {
            sessionId = "eidos-" + Guid.NewGuid().ToString("N").Substring(0, 10);

            if (StageController != null && Hud != null)
            {
                StageController.IsPointerOverUi = () => Hud.IsPointerOverUi;
            }

            if (Hud != null)
            {
                Hud.OnSubmitMessage += HandleSubmitMessage;
                Hud.OnUserTyping += HandleUserTyping;
                Hud.OnResetConversation += HandleResetConversation;
                Hud.OnResetCamera += HandleResetCamera;
                Hud.OnVoiceToggled += HandleVoiceToggled;
                Hud.OnTransportModeChanged += HandleTransportModeChanged;
                Hud.OnBackendUrlChanged += HandleBackendUrlChanged;
                Hud.OnPingBackendRequested += HandlePingBackend;
                Hud.OnByokConfigChanged += HandleByokConfigChanged;
                Hud.OnStimulusLockChanged += HandleStimulusLockChanged;
            }

            StartCoroutine(RunOpeningGreeting());
        }

        private void Update()
        {
            if (Hud != null && StateMachine != null)
            {
                Hud.UpdateTelemetry(StateMachine, lastLatencyMs);
            }
        }

        private IEnumerator RunOpeningGreeting()
        {
            yield return new WaitForSeconds(0.45f);
            ChatResponsePayload intro = new ChatResponsePayload
            {
                reply = "Welcome to the EIDOS-01 Embodied Dialogue Lab. This standalone demo runs locally in your browser with zero bundled API keys. Try a prompt chip below, connect the Python FastAPI backend, or test an endpoint in the BYOK LLM tab.",
                emotion = "curious",
                valence = 0.44f,
                arousal = 0.32f,
                gesture = "greet",
                intensity = 0.80f,
                speech_cadence = SimulatedDialogueEngine.BuildCadenceFromText("Welcome to the EIDOS-01 Embodied Dialogue Lab."),
                provider = "local_rule_engine",
                simulated = true,
                latency_ms = 0,
                memory_turns = 0
            };
            yield return StartCoroutine(PlayResponseSequence(intro, false));
        }

        private void HandleUserTyping()
        {
            if (turnInFlight || StateMachine == null) return;
            if (StateMachine.Phase == AgentPhase.Idle)
            {
                StateMachine.SetPhase(AgentPhase.Listening);
            }
        }

        private void HandleSubmitMessage(string message)
        {
            if (turnInFlight || string.IsNullOrWhiteSpace(message)) return;
            if (activeTurnRoutine != null) StopCoroutine(activeTurnRoutine);
            activeTurnRoutine = StartCoroutine(ExecuteConversationTurn(message.Trim()));
        }

        private void HandleResetConversation()
        {
            if (activeTurnRoutine != null) StopCoroutine(activeTurnRoutine);
            VoiceBridge?.Stop();
            externalSpeechDone = true;
            isSpeakingTurn = false;
            activeFullText = string.Empty;
            activeRevealedChars = 0;
            turnInFlight = false;
            lastLatencyMs = 0;
            localEngine.Reset();
            byokHistory.Clear();
            stimulusLocked = false;
            lockedGesture = GestureType.None;
            if (StateMachine != null)
            {
                StateMachine.AffectLocked = false;
                StateMachine.ResetState();
            }
            if (Hud != null)
            {
                Hud.ClearStimulusSelection();
                Hud.ClearTranscript();
                Hud.SetInputEnabled(true);
            }
            if (transportMode == TransportMode.PythonBackend && BackendClient != null)
            {
                StartCoroutine(BackendClient.ResetSession(sessionId));
            }
            sessionId = "eidos-" + Guid.NewGuid().ToString("N").Substring(0, 10);
            StartCoroutine(RunOpeningGreeting());
        }

        private void HandleResetCamera()
        {
            if (StageController != null) StageController.ResetView();
        }

        private void HandleVoiceToggled(bool enabled)
        {
            if (VoiceBridge == null) return;
            VoiceBridge.VoiceEnabled = enabled;
            if (!enabled)
            {
                VoiceBridge.Stop();
                externalSpeechDone = true;
            }
            else if (isSpeakingTurn && !string.IsNullOrWhiteSpace(activeFullText))
            {
                string remaining = ExtractRemainingPhrase(activeFullText, activeRevealedChars);
                if (!string.IsNullOrWhiteSpace(remaining))
                {
                    bool resumed = VoiceBridge.Speak(remaining, activeValence, activeArousal);
                    externalSpeechDone = !resumed;
                }
            }
        }

        private static string ExtractRemainingPhrase(string fullText, int revealedChars)
        {
            if (string.IsNullOrEmpty(fullText)) return string.Empty;
            int idx = Mathf.Clamp(revealedChars, 0, fullText.Length);
            if (idx >= fullText.Length - 2) return string.Empty;
            while (idx > 0 && !char.IsWhiteSpace(fullText[idx - 1]))
            {
                idx--;
            }
            return fullText.Substring(idx).Trim();
        }

        public void OnExternalSpeechPulse(string unused)
        {
            StateMachine?.BoostSpeechPulse();
        }

        public void OnExternalSpeechEnded(string unused)
        {
            externalSpeechDone = true;
        }

        public void OnExternalByokConfigured(string jsonPayload)
        {
            if (string.IsNullOrWhiteSpace(jsonPayload)) return;
            try
            {
                ByokExternalConfigPayload cfg = JsonUtility.FromJson<ByokExternalConfigPayload>(jsonPayload);
                if (cfg == null) return;
                byokEndpoint = cfg.endpoint ?? string.Empty;
                byokModel = cfg.model ?? string.Empty;
                byokApiKey = cfg.api_key ?? string.Empty;
                Hud?.ApplyExternalByokConfig(byokEndpoint, byokModel, byokApiKey);
                if (transportMode == TransportMode.DirectByokLlm)
                {
                    Hud?.SetModeBadge(false, "byok:" + (string.IsNullOrWhiteSpace(byokModel) ? "llm" : byokModel));
                    bool hasKey = !string.IsNullOrWhiteSpace(byokApiKey);
                    Hud?.SetBackendStatus(
                        hasKey
                            ? "BYOK ready (key in RAM only, never saved). Send a message to test."
                            : "Enter an API key (RAM only, never saved) or use a local Ollama URL.",
                        false);
                }
            }
            catch
            {
            }
        }

        public void OnExternalDomFieldChanged(string jsonPayload)
        {
            if (string.IsNullOrWhiteSpace(jsonPayload)) return;
            try
            {
                DomFieldEventPayload ev = JsonUtility.FromJson<DomFieldEventPayload>(jsonPayload);
                if (ev != null) Hud?.ApplyExternalFieldValue(ev.field_id, ev.value);
            }
            catch
            {
            }
        }

        public void OnExternalDomFieldSubmitted(string jsonPayload)
        {
            if (string.IsNullOrWhiteSpace(jsonPayload)) return;
            try
            {
                DomFieldEventPayload ev = JsonUtility.FromJson<DomFieldEventPayload>(jsonPayload);
                if (ev != null && ev.field_id == "chat")
                {
                    Hud?.SubmitExternalChat(ev.value);
                }
            }
            catch
            {
            }
        }

        private void HandleTransportModeChanged(TransportMode mode)
        {
            transportMode = mode;
            if (mode == TransportMode.LocalDemo)
            {
                Hud?.SetModeBadge(true, "local_rule_engine");
                Hud?.SetBackendStatus("Static client-side demo active (zero keys bundled).", false);
            }
            else if (mode == TransportMode.PythonBackend)
            {
                Hud?.SetBackendStatus("Recommended: keys stay server-side. Pinging backend...", false);
                if (BackendClient != null) HandlePingBackend(BackendClient.BaseUrl);
            }
            else
            {
                bool hasKey = !string.IsNullOrWhiteSpace(byokApiKey);
                Hud?.SetModeBadge(false, "byok:" + (string.IsNullOrWhiteSpace(byokModel) ? "llm" : byokModel));
                Hud?.SetBackendStatus(
                    hasKey
                        ? "BYOK ready (key in RAM only, never saved). Send a message to test."
                        : "Enter an API key (RAM only, never saved) or use a local Ollama URL.",
                    false);
            }
        }

        private void HandleBackendUrlChanged(string url)
        {
            BackendClient?.SetBaseUrl(url);
        }

        private void HandleByokConfigChanged(string endpoint, string model, string apiKey)
        {
            byokEndpoint = endpoint ?? string.Empty;
            byokModel = model ?? string.Empty;
            byokApiKey = apiKey ?? string.Empty;
            if (transportMode == TransportMode.DirectByokLlm)
            {
                Hud?.SetModeBadge(false, "byok:" + (string.IsNullOrWhiteSpace(byokModel) ? "llm" : byokModel));
            }
        }

        private void HandlePingBackend(string url)
        {
            if (BackendClient == null) return;
            BackendClient.SetBaseUrl(url);
            Hud?.SetBackendStatus("Pinging " + BackendClient.BaseUrl + "/health ...", false);
            StartCoroutine(BackendClient.CheckHealth((ok, health, err) =>
            {
                if (ok && health != null)
                {
                    string providerText = health.llm_configured
                        ? health.model
                        : "python_rule_fallback";
                    Hud?.SetBackendStatus("Connected (" + health.mode + "): " + providerText, false);
                    if (transportMode == TransportMode.PythonBackend) Hud?.SetModeBadge(!health.llm_configured, providerText);
                }
                else
                {
                    Hud?.SetBackendStatus("Backend unreachable (" + err + "). Local demo fallback ready.", true);
                }
            }));
        }

        private void HandleStimulusLockChanged(bool locked, EmotionState emotion, GestureType gesture)
        {
            stimulusLocked = locked;
            lockedEmotion = emotion;
            lockedGesture = gesture;
            if (StateMachine != null)
            {
                StateMachine.AffectLocked = locked;
                if (locked && !turnInFlight)
                {
                    StateMachine.TriggerStimulus(emotion, gesture);
                }
            }
        }

        private IEnumerator ExecuteConversationTurn(string userMessage)
        {
            turnInFlight = true;
            Hud?.SetInputEnabled(false);
            Hud?.AppendUserMessage(userMessage);
            StateMachine?.SetPhase(AgentPhase.Thinking);

            ChatResponsePayload response = null;

            if (transportMode == TransportMode.PythonBackend && BackendClient != null)
            {
                bool finished = false;
                bool success = false;
                string errorMsg = null;

                ChatRequestPayload req = new ChatRequestPayload
                {
                    session_id = sessionId,
                    message = userMessage,
                    current_affect = StateMachine != null ? StateMachine.CreateSnapshot() : null
                };

                StartCoroutine(BackendClient.SendChat(req, (ok, payload, err) =>
                {
                    success = ok;
                    response = payload;
                    errorMsg = err;
                    finished = true;
                }));

                while (!finished) yield return null;

                if (success && response != null)
                {
                    Hud?.SetBackendStatus("Live turn OK (" + response.latency_ms + " ms, turns=" + response.memory_turns + ")", false);
                }
                else
                {
                    Hud?.SetBackendStatus("Backend failed (" + errorMsg + ") — fell back to local engine.", true);
                    response = localEngine.GenerateResponse(userMessage, StateMachine != null ? StateMachine.CreateSnapshot() : null);
                    yield return new WaitForSeconds(0.45f);
                }
            }
            else if (transportMode == TransportMode.DirectByokLlm && BackendClient != null)
            {
                bool isLocalLoopback = !string.IsNullOrWhiteSpace(byokEndpoint) &&
                    (byokEndpoint.Contains("localhost") || byokEndpoint.Contains("127.0.0.1"));
                if (string.IsNullOrWhiteSpace(byokApiKey) && !isLocalLoopback)
                {
                    Hud?.SetBackendStatus("No BYOK API key entered — fell back to local engine.", true);
                    response = localEngine.GenerateResponse(userMessage, StateMachine != null ? StateMachine.CreateSnapshot() : null);
                    yield return new WaitForSeconds(0.45f);
                }
                else
                {
                    bool finished = false;
                    bool success = false;
                    string errorMsg = null;
                    int nextTurns = (byokHistory.Count / 2) + 1;

                    StartCoroutine(BackendClient.SendDirectLlmChat(
                        byokEndpoint,
                        byokModel,
                        byokApiKey,
                        byokHistory,
                        userMessage,
                        StateMachine != null ? StateMachine.CreateSnapshot() : null,
                        nextTurns,
                        (ok, payload, err) =>
                        {
                            success = ok;
                            response = payload;
                            errorMsg = err;
                            finished = true;
                        }));

                    while (!finished) yield return null;

                    if (success && response != null)
                    {
                        byokHistory.Add(new DirectLlmMessage { role = "user", content = userMessage });
                        byokHistory.Add(new DirectLlmMessage { role = "assistant", content = response.reply });
                        while (byokHistory.Count > 24) byokHistory.RemoveAt(0);
                        Hud?.SetBackendStatus("BYOK OK (" + response.latency_ms + " ms, key in RAM only)", false);
                    }
                    else
                    {
                        Hud?.SetBackendStatus("BYOK failed (" + errorMsg + ") — check key/CORS or use Python API.", true);
                        response = localEngine.GenerateResponse(userMessage, StateMachine != null ? StateMachine.CreateSnapshot() : null);
                        yield return new WaitForSeconds(0.45f);
                    }
                }
            }
            else
            {
                response = localEngine.GenerateResponse(userMessage, StateMachine != null ? StateMachine.CreateSnapshot() : null);
                float thinkDelay = Mathf.Clamp(response.latency_ms / 1000f, 0.42f, 0.85f);
                yield return new WaitForSeconds(thinkDelay);
            }

            yield return StartCoroutine(PlayResponseSequence(response, true));

            turnInFlight = false;
            Hud?.SetInputEnabled(true);
        }

        private IEnumerator PlayResponseSequence(ChatResponsePayload response, bool speakAudio)
        {
            if (response == null) yield break;

            EmotionState emotion = stimulusLocked ? lockedEmotion : AffectiveCatalog.ParseEmotion(response.emotion);
            GestureType gesture = stimulusLocked ? lockedGesture : AffectiveCatalog.ParseGesture(response.gesture);
            float valence = response.valence;
            float arousal = response.arousal;
            if (stimulusLocked)
            {
                Vector2 coords = AffectiveCatalog.GetDefaultCoordinates(lockedEmotion);
                valence = coords.x;
                arousal = coords.y;
            }
            lastLatencyMs = response.latency_ms;

            Hud?.SetModeBadge(response.simulated, response.provider);

            string fullText = response.reply ?? string.Empty;
            activeFullText = fullText;
            activeRevealedChars = 0;
            activeValence = valence;
            activeArousal = arousal;
            isSpeakingTurn = true;

            bool usingVoice = speakAudio && VoiceBridge != null && VoiceBridge.Speak(fullText, valence, arousal);
            externalSpeechDone = !usingVoice;

            float textDuration = Mathf.Clamp(fullText.Length * 0.042f, 2.4f, 8.0f);
            float maxVoiceDuration = Mathf.Clamp(fullText.Length * 0.072f, 3.4f, 15.0f);

            if (StateMachine != null)
            {
                StateMachine.ApplyAffectiveTurn(
                    emotion,
                    valence,
                    arousal,
                    gesture,
                    response.intensity > 0f ? response.intensity : 0.78f,
                    response.speech_cadence,
                    usingVoice ? maxVoiceDuration : textDuration);
                StateMachine.SetPhase(AgentPhase.Speaking);
            }

            Hud?.BeginAgentMessage(emotion, response.simulated, response.latency_ms);

            float elapsed = 0f;
            int lastCharCount = -1;
            while (elapsed < textDuration || (!externalSpeechDone && elapsed < maxVoiceDuration))
            {
                elapsed += Time.deltaTime;
                float textNorm = Mathf.Clamp01(elapsed / textDuration);
                float speechNorm = Mathf.Clamp01(elapsed / (usingVoice ? maxVoiceDuration : textDuration));
                StateMachine?.UpdateSpeechProgress(speechNorm);

                int chars = Mathf.Clamp(Mathf.CeilToInt(textNorm * fullText.Length), 0, fullText.Length);
                activeRevealedChars = chars;
                if (chars != lastCharCount)
                {
                    lastCharCount = chars;
                    Hud?.UpdateStreamingText(fullText.Substring(0, chars));
                }
                yield return null;
            }

            isSpeakingTurn = false;
            activeRevealedChars = fullText.Length;
            Hud?.UpdateStreamingText(fullText);
            StateMachine?.UpdateSpeechProgress(1f);
            StateMachine?.SetPhase(AgentPhase.Idle);
        }
    }
}
