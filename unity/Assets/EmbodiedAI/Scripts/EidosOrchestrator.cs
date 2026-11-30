using System;
using System.Collections;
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

        private readonly SimulatedDialogueEngine localEngine = new SimulatedDialogueEngine();
        private string sessionId;
        private bool useBackend = false;
        private bool turnInFlight = false;
        private int lastLatencyMs = 0;
        private bool externalSpeechDone = true;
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
                Hud.OnBackendSettingsChanged += HandleBackendSettingsChanged;
                Hud.OnPingBackendRequested += HandlePingBackend;
                Hud.OnStimulusRequested += HandleStimulusRequested;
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
                reply = "Welcome to the EIDOS-01 Embodied Dialogue Lab. Ask a question below, select a prompt chip, or connect the optional Python FastAPI backend to test live LLM-driven affective animation.",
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
            turnInFlight = false;
            lastLatencyMs = 0;
            localEngine.Reset();
            if (StateMachine != null) StateMachine.ResetState();
            if (Hud != null)
            {
                Hud.ClearTranscript();
                Hud.SetInputEnabled(true);
            }
            if (useBackend && BackendClient != null)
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
            if (VoiceBridge != null)
            {
                VoiceBridge.VoiceEnabled = enabled;
                if (!enabled)
                {
                    VoiceBridge.Stop();
                    externalSpeechDone = true;
                }
            }
        }

        public void OnExternalSpeechPulse(string unused)
        {
            StateMachine?.BoostSpeechPulse();
        }

        public void OnExternalSpeechEnded(string unused)
        {
            externalSpeechDone = true;
        }

        private void HandleBackendSettingsChanged(bool enabled, string url)
        {
            useBackend = enabled;
            if (BackendClient != null) BackendClient.SetBaseUrl(url);
            if (!useBackend)
            {
                Hud?.SetModeBadge(true, "local_rule_engine");
                Hud?.SetBackendStatus("Standalone local engine active.", false);
            }
            else
            {
                Hud?.SetBackendStatus("Python API selected. Click Ping or send a message.", false);
                HandlePingBackend(url);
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
                    if (useBackend) Hud?.SetModeBadge(!health.llm_configured, providerText);
                }
                else
                {
                    Hud?.SetBackendStatus("Backend unreachable (" + err + "). Local demo fallback ready.", true);
                }
            }));
        }

        private void HandleStimulusRequested(EmotionState emotion, GestureType gesture)
        {
            if (turnInFlight || StateMachine == null) return;
            StateMachine.TriggerStimulus(emotion, gesture);
        }

        private IEnumerator ExecuteConversationTurn(string userMessage)
        {
            turnInFlight = true;
            Hud?.SetInputEnabled(false);
            Hud?.AppendUserMessage(userMessage);
            StateMachine?.SetPhase(AgentPhase.Thinking);

            ChatResponsePayload response = null;

            if (useBackend && BackendClient != null)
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

            EmotionState emotion = AffectiveCatalog.ParseEmotion(response.emotion);
            GestureType gesture = AffectiveCatalog.ParseGesture(response.gesture);
            lastLatencyMs = response.latency_ms;

            Hud?.SetModeBadge(response.simulated, response.provider);

            string fullText = response.reply ?? string.Empty;
            bool usingVoice = speakAudio && VoiceBridge != null && VoiceBridge.Speak(fullText, response.valence, response.arousal);
            externalSpeechDone = !usingVoice;

            float textDuration = usingVoice
                ? Mathf.Clamp(fullText.Length * 0.036f, 2.2f, 7.2f)
                : Mathf.Clamp(fullText.Length * 0.026f, 1.8f, 6.2f);
            float maxVoiceDuration = Mathf.Clamp(fullText.Length * 0.068f, 3.2f, 14.0f);

            if (StateMachine != null)
            {
                StateMachine.ApplyAffectiveTurn(
                    emotion,
                    response.valence,
                    response.arousal,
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
                if (chars != lastCharCount)
                {
                    lastCharCount = chars;
                    Hud?.UpdateStreamingText(fullText.Substring(0, chars));
                }
                yield return null;
            }

            Hud?.UpdateStreamingText(fullText);
            StateMachine?.UpdateSpeechProgress(1f);
            StateMachine?.SetPhase(AgentPhase.Idle);
        }
    }
}
