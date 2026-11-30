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
        private bool isOpeningGreetingTurn = false;
        private bool activeAllowAudio = false;
        private ChatResponsePayload activeResponsePayload = null;
        private ChatResponsePayload pendingBlockedGreeting = null;
        private Coroutine openingRoutine;
        private bool stimulusLocked = false;
        private EmotionState lockedEmotion = EmotionState.Curious;
        private GestureType lockedGesture = GestureType.None;
        private EmotionState activeEmotion = EmotionState.Curious;
        private GestureType activeGesture = GestureType.Explain;
        private EmotionState turnAutoEmotion = EmotionState.Curious;
        private GestureType turnAutoGesture = GestureType.Explain;
        private float turnAutoValence = 0.2f;
        private float turnAutoArousal = 0.1f;
        private string activeFullText = string.Empty;
        private int activeRevealedChars = 0;
        private int activeSpeechBaseCharOffset = 0;
        private int activeLastReportedCharOffset = 0;
        private float activeSpeechSegmentStartTime = 0f;
        private float activeSpeechRate = 1f;
        private float activeElapsed = 0f;
        private float activeMaxVoiceDuration = 4f;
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

            openingRoutine = StartCoroutine(RunOpeningGreeting());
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
            isOpeningGreetingTurn = true;
            yield return StartCoroutine(PlayResponseSequence(intro, true, true));
            isOpeningGreetingTurn = false;
        }

        private IEnumerator ReplayOpeningVoiceOnly(ChatResponsePayload intro)
        {
            if (intro == null) yield break;
            isOpeningGreetingTurn = true;
            yield return StartCoroutine(PlayResponseSequence(intro, true, false));
            isOpeningGreetingTurn = false;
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
            if (openingRoutine != null)
            {
                StopCoroutine(openingRoutine);
                openingRoutine = null;
                isOpeningGreetingTurn = false;
                isSpeakingTurn = false;
                VoiceBridge?.Stop();
            }
            pendingBlockedGreeting = null;
            VoiceBridge?.HideAudioUnlockPrompt();
            if (activeTurnRoutine != null) StopCoroutine(activeTurnRoutine);
            activeTurnRoutine = StartCoroutine(ExecuteConversationTurn(message.Trim()));
        }

        private void HandleResetConversation()
        {
            if (openingRoutine != null)
            {
                StopCoroutine(openingRoutine);
                openingRoutine = null;
            }
            if (activeTurnRoutine != null) StopCoroutine(activeTurnRoutine);
            VoiceBridge?.Stop();
            VoiceBridge?.HideAudioUnlockPrompt();
            externalSpeechDone = true;
            isSpeakingTurn = false;
            isOpeningGreetingTurn = false;
            activeAllowAudio = false;
            pendingBlockedGreeting = null;
            activeResponsePayload = null;
            activeFullText = string.Empty;
            activeRevealedChars = 0;
            activeSpeechBaseCharOffset = 0;
            activeLastReportedCharOffset = 0;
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
            openingRoutine = StartCoroutine(RunOpeningGreeting());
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
                VoiceBridge.HideAudioUnlockPrompt();
                pendingBlockedGreeting = null;
                externalSpeechDone = true;
            }
            else if (isSpeakingTurn && activeAllowAudio && !string.IsNullOrWhiteSpace(activeFullText))
            {
                SpeakRemainingFromCurrentPosition();
            }
        }

        private int GetCurrentSpokenCharIndex()
        {
            if (string.IsNullOrEmpty(activeFullText)) return 0;
            if (activeAllowAudio && VoiceBridge != null && VoiceBridge.VoiceEnabled && !externalSpeechDone)
            {
                if (activeLastReportedCharOffset > activeSpeechBaseCharOffset)
                {
                    return Mathf.Clamp(activeLastReportedCharOffset, 0, activeFullText.Length);
                }
                float segElapsed = Mathf.Max(0f, Time.time - activeSpeechSegmentStartTime);
                int est = activeSpeechBaseCharOffset + Mathf.FloorToInt(segElapsed * 13.5f * Mathf.Clamp(activeSpeechRate, 0.70f, 1.40f));
                return Mathf.Clamp(est, activeSpeechBaseCharOffset, activeFullText.Length);
            }
            return Mathf.Clamp(Mathf.Max(activeLastReportedCharOffset, activeRevealedChars), 0, activeFullText.Length);
        }

        private static int GetWordStartOffset(string fullText, int rawCharIndex)
        {
            if (string.IsNullOrEmpty(fullText)) return 0;
            int idx = Mathf.Clamp(rawCharIndex, 0, fullText.Length);
            while (idx > 0 && idx < fullText.Length && !char.IsWhiteSpace(fullText[idx - 1]))
            {
                idx--;
            }
            while (idx < fullText.Length && char.IsWhiteSpace(fullText[idx]))
            {
                idx++;
            }
            return idx;
        }

        private void GetActiveNeuralTtsAuth(out string endpoint, out string apiKey)
        {
            if (transportMode == TransportMode.DirectByokLlm &&
                !string.IsNullOrWhiteSpace(byokApiKey) &&
                !string.IsNullOrWhiteSpace(WebVoiceBridge.ResolveOpenAiTtsUrl(byokEndpoint)))
            {
                endpoint = byokEndpoint;
                apiKey = byokApiKey;
                return;
            }
            endpoint = string.Empty;
            apiKey = string.Empty;
        }

        private void SpeakRemainingFromCurrentPosition()
        {
            if (VoiceBridge == null || !VoiceBridge.VoiceEnabled || string.IsNullOrWhiteSpace(activeFullText)) return;
            int spokenIdx = GetCurrentSpokenCharIndex();
            int wordStart = GetWordStartOffset(activeFullText, spokenIdx);
            if (wordStart >= activeFullText.Length - 2) return;

            string remaining = activeFullText.Substring(wordStart).Trim();
            if (string.IsNullOrWhiteSpace(remaining)) return;

            WebVoiceBridge.GetEmotionProsody(activeEmotion, activeValence, activeArousal, out float rate, out _, out _);
            activeSpeechBaseCharOffset = wordStart;
            activeLastReportedCharOffset = wordStart;
            activeSpeechSegmentStartTime = Time.time;
            activeSpeechRate = rate;

            float estDur = WebVoiceBridge.EstimateSpeechDuration(remaining, rate);
            activeMaxVoiceDuration = Mathf.Max(activeMaxVoiceDuration, activeElapsed + estDur + 3.2f);

            GetActiveNeuralTtsAuth(out string ttsEp, out string ttsKey);
            bool started = VoiceBridge.Speak(remaining, activeEmotion, activeValence, activeArousal, ttsEp, ttsKey);
            externalSpeechDone = !started;
        }

        public void OnExternalSpeechPulse(string unused)
        {
            StateMachine?.BoostSpeechPulse();
        }

        public void OnExternalSpeechProgress(string charIndexStr)
        {
            if (!isSpeakingTurn || string.IsNullOrEmpty(activeFullText)) return;
            if (int.TryParse(charIndexStr, out int relOffset))
            {
                int globalOffset = Mathf.Clamp(activeSpeechBaseCharOffset + relOffset, activeLastReportedCharOffset, activeFullText.Length);
                activeLastReportedCharOffset = globalOffset;
            }
        }

        public void OnExternalSpeechEnded(string unused)
        {
            externalSpeechDone = true;
        }

        public void OnExternalSpeechBlocked(string unused)
        {
            externalSpeechDone = true;
            if (isOpeningGreetingTurn && activeResponsePayload != null)
            {
                pendingBlockedGreeting = activeResponsePayload;
            }
        }

        public void OnExternalAudioUnlocked(string source)
        {
            VoiceBridge?.HideAudioUnlockPrompt();
            if (turnInFlight || VoiceBridge == null || !VoiceBridge.VoiceEnabled) return;

            if (isSpeakingTurn && isOpeningGreetingTurn && activeAllowAudio)
            {
                pendingBlockedGreeting = null;
                SpeakRemainingFromCurrentPosition();
                return;
            }

            if (source == "pill" && !isSpeakingTurn && pendingBlockedGreeting != null)
            {
                ChatResponsePayload replay = pendingBlockedGreeting;
                pendingBlockedGreeting = null;
                if (openingRoutine != null) StopCoroutine(openingRoutine);
                openingRoutine = StartCoroutine(ReplayOpeningVoiceOnly(replay));
            }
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
            if (StateMachine == null) return;

            StateMachine.AffectLocked = locked;

            if (isSpeakingTurn)
            {
                EmotionState targetEmotion;
                GestureType targetGesture;
                float targetV;
                float targetA;
                if (locked)
                {
                    targetEmotion = emotion;
                    targetGesture = gesture;
                    Vector2 coords = AffectiveCatalog.GetDefaultCoordinates(emotion);
                    targetV = coords.x;
                    targetA = coords.y;
                }
                else
                {
                    targetEmotion = turnAutoEmotion;
                    targetGesture = turnAutoGesture;
                    targetV = turnAutoValence;
                    targetA = turnAutoArousal;
                }

                activeEmotion = targetEmotion;
                activeGesture = targetGesture;
                activeValence = targetV;
                activeArousal = targetA;

                float remainingSec = Mathf.Max(2.2f, activeMaxVoiceDuration - activeElapsed);
                StateMachine.ApplyMidSpeechStimulus(targetEmotion, targetGesture, targetV, targetA, remainingSec);
                Hud?.UpdateActiveAgentEmotion(targetEmotion);

                if (activeAllowAudio && VoiceBridge != null && VoiceBridge.VoiceEnabled)
                {
                    SpeakRemainingFromCurrentPosition();
                }
                return;
            }

            if (turnInFlight)
            {
                if (locked)
                {
                    Vector2 coords = AffectiveCatalog.GetDefaultCoordinates(emotion);
                    StateMachine.ApplyMidSpeechStimulus(emotion, gesture, coords.x, coords.y, 4.0f);
                }
                return;
            }

            if (locked)
            {
                StateMachine.TriggerStimulus(emotion, gesture);
            }
        }

        private IEnumerator ExecuteConversationTurn(string userMessage)
        {
            turnInFlight = true;
            Hud?.SetInputEnabled(false);
            Hud?.AppendUserMessage(userMessage);
            StateMachine?.SetPhase(AgentPhase.Thinking);

            EmotionState? forcedEmotion = stimulusLocked ? (EmotionState?)lockedEmotion : null;
            GestureType? forcedGesture = stimulusLocked ? (GestureType?)lockedGesture : null;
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
                    response = localEngine.GenerateResponse(userMessage, StateMachine != null ? StateMachine.CreateSnapshot() : null, forcedEmotion, forcedGesture);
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
                    response = localEngine.GenerateResponse(userMessage, StateMachine != null ? StateMachine.CreateSnapshot() : null, forcedEmotion, forcedGesture);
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
                        },
                        forcedEmotion));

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
                        response = localEngine.GenerateResponse(userMessage, StateMachine != null ? StateMachine.CreateSnapshot() : null, forcedEmotion, forcedGesture);
                        yield return new WaitForSeconds(0.45f);
                    }
                }
            }
            else
            {
                response = localEngine.GenerateResponse(userMessage, StateMachine != null ? StateMachine.CreateSnapshot() : null, forcedEmotion, forcedGesture);
                float thinkDelay = Mathf.Clamp(response.latency_ms / 1000f, 0.42f, 0.85f);
                yield return new WaitForSeconds(thinkDelay);
            }

            yield return StartCoroutine(PlayResponseSequence(response, true, true));

            turnInFlight = false;
            Hud?.SetInputEnabled(true);
        }

        private IEnumerator PlayResponseSequence(ChatResponsePayload response, bool speakAudio, bool appendBubble)
        {
            if (response == null) yield break;

            activeResponsePayload = response;
            turnAutoEmotion = AffectiveCatalog.ParseEmotion(response.emotion);
            turnAutoGesture = AffectiveCatalog.ParseGesture(response.gesture);
            turnAutoValence = response.valence;
            turnAutoArousal = response.arousal;

            EmotionState emotion = stimulusLocked ? lockedEmotion : turnAutoEmotion;
            GestureType gesture = stimulusLocked ? lockedGesture : turnAutoGesture;
            float valence = turnAutoValence;
            float arousal = turnAutoArousal;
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
            activeRevealedChars = appendBubble ? 0 : fullText.Length;
            activeEmotion = emotion;
            activeGesture = gesture;
            activeValence = valence;
            activeArousal = arousal;
            activeAllowAudio = speakAudio;
            activeSpeechBaseCharOffset = 0;
            activeLastReportedCharOffset = 0;
            activeSpeechSegmentStartTime = Time.time;
            activeElapsed = 0f;
            isSpeakingTurn = true;

            WebVoiceBridge.GetEmotionProsody(emotion, valence, arousal, out float prosodyRate, out _, out _);
            activeSpeechRate = prosodyRate;

            GetActiveNeuralTtsAuth(out string ttsEp, out string ttsKey);
            bool usingVoice = speakAudio && VoiceBridge != null && VoiceBridge.Speak(fullText, emotion, valence, arousal, ttsEp, ttsKey);
            externalSpeechDone = !usingVoice;

            float textDuration = appendBubble ? Mathf.Clamp(fullText.Length * 0.042f, 2.4f, 8.0f) : 0.8f;
            float estVoice = WebVoiceBridge.EstimateSpeechDuration(fullText, prosodyRate);
            activeMaxVoiceDuration = Mathf.Clamp(estVoice + 3.0f, 3.6f, 26.0f);

            if (StateMachine != null)
            {
                StateMachine.ApplyAffectiveTurn(
                    emotion,
                    valence,
                    arousal,
                    gesture,
                    response.intensity > 0f ? response.intensity : 0.78f,
                    response.speech_cadence,
                    usingVoice ? activeMaxVoiceDuration : textDuration);
                StateMachine.SetPhase(AgentPhase.Speaking);
            }

            if (appendBubble)
            {
                Hud?.BeginAgentMessage(emotion, response.simulated, response.latency_ms);
            }
            else
            {
                Hud?.UpdateActiveAgentEmotion(emotion);
            }

            int lastCharCount = -1;
            while (activeElapsed < textDuration || (!externalSpeechDone && activeElapsed < activeMaxVoiceDuration))
            {
                activeElapsed += Time.deltaTime;
                float speechSpan = !externalSpeechDone ? activeMaxVoiceDuration : textDuration;
                float speechNorm = Mathf.Clamp01(activeElapsed / Mathf.Max(0.5f, speechSpan));
                StateMachine?.UpdateSpeechProgress(speechNorm);

                if (appendBubble)
                {
                    float textNorm = Mathf.Clamp01(activeElapsed / textDuration);
                    int chars = Mathf.Clamp(Mathf.CeilToInt(textNorm * fullText.Length), 0, fullText.Length);
                    activeRevealedChars = chars;
                    if (chars != lastCharCount)
                    {
                        lastCharCount = chars;
                        Hud?.UpdateStreamingText(fullText.Substring(0, chars));
                    }
                }
                yield return null;
            }

            isSpeakingTurn = false;
            activeAllowAudio = false;
            activeRevealedChars = fullText.Length;
            if (appendBubble) Hud?.UpdateStreamingText(fullText);
            StateMachine?.UpdateSpeechProgress(1f);
            StateMachine?.SetPhase(AgentPhase.Idle);
        }
    }
}
