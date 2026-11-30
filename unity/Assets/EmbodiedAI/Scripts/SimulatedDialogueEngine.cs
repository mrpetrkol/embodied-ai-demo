using System;
using System.Collections.Generic;
using UnityEngine;

namespace Eidos
{
    public class SimulatedDialogueEngine
    {
        private readonly List<string> historyTopics = new List<string>();
        private int turnCount = 0;

        public void Reset()
        {
            historyTopics.Clear();
            turnCount = 0;
        }

        public ChatResponsePayload GenerateResponse(
            string userMessage,
            AffectSnapshotPayload currentAffect,
            EmotionState? forcedEmotion = null,
            GestureType? forcedGesture = null)
        {
            turnCount++;
            string raw = (userMessage ?? string.Empty).Trim();
            string lower = raw.ToLowerInvariant();

            string reply;
            EmotionState emotion;
            GestureType gesture;
            float valence;
            float arousal;
            float intensity;
            string topic;

            if (MatchesAny(lower, "hello", "hi ", "hey", "greet", "introduce", "who are you", "what are you"))
            {
                topic = "intro";
                emotion = EmotionState.Joyful;
                gesture = GestureType.Greet;
                valence = 0.72f;
                arousal = 0.48f;
                intensity = 0.84f;
                reply = "Hello. I am EIDOS-01, a real-time embodied dialogue prototype built around continuous valence-arousal affect modeling, procedural skeletal gestures, and a decoupled Python LLM backend. Right now I am running in local simulated mode so you can inspect every behavioral layer without external credentials.";
            }
            else if (MatchesAny(lower, "einstein", "relativity", "spacetime", "gravity", "physics", "light", "quantum"))
            {
                topic = "physics";
                emotion = EmotionState.Curious;
                gesture = GestureType.Explain;
                valence = 0.56f;
                arousal = 0.46f;
                intensity = 0.88f;
                reply = "Imagine spacetime not as an empty stage, but as a responsive geometric fabric. Mass and energy curve that geometry, and free-falling objects simply follow the straightest available geodesics. Bringing scientific explanations like this into embodied dialogue is what makes platforms such as Digital Einstein compelling: posture, gaze, and pacing reinforce conceptual clarity.";
            }
            else if (MatchesAny(lower, "emotion", "affect", "valence", "arousal", "circumplex", "feel", "mood"))
            {
                topic = "affect";
                emotion = EmotionState.Thoughtful;
                gesture = GestureType.Explain;
                valence = 0.34f;
                arousal = 0.16f;
                intensity = 0.80f;
                reply = "Instead of jumping rigidly between canned animations, my affective controller integrates target states across Russell's two-dimensional valence-arousal circumplex. Watch the telemetry plot on the right: valence modulates brow contour, smile curvature, and chest resonance, while arousal scales gesture amplitude, blinking dynamics, and breathing tempo.";
            }
            else if (MatchesAny(lower, "host", "github.io", "github pages", "static", "leak", "privacy", "credential", "locally hosted", "api key"))
            {
                topic = "hosting";
                emotion = EmotionState.Thoughtful;
                gesture = GestureType.Explain;
                valence = 0.42f;
                arousal = 0.22f;
                intensity = 0.84f;
                reply = "This WebGL demo is statically hosted directly on GitHub Pages with zero API keys bundled in the build, so credentials can never leak. Standalone mode runs locally in WebAssembly; to test a real LLM, connect the accompanying Python FastAPI backend so keys stay server-side, or enter your own temporary key in the BYOK LLM tab in memory only.";
            }
            else if (MatchesAny(lower, "llm", "real ai", "actually", "simulated", "fake", "backend", "python", "architecture", "fastapi"))
            {
                topic = "architecture";
                emotion = EmotionState.Skeptical;
                gesture = GestureType.Skeptical;
                valence = -0.14f;
                arousal = 0.24f;
                intensity = 0.76f;
                reply = "Fair question—and transparency matters in research prototypes. In this standalone view I am driven by a deterministic local C# dialogue engine, clearly flagged as SIMULATED LOCAL. When you start the accompanying Python FastAPI service with an LLM API key, Unity exchanges strict JSON affect-and-dialogue contracts with a real language model while keeping credentials strictly server-side.";
            }
            else if (MatchesAny(lower, "overwhelmed", "stressed", "tired", "sad", "anxious", "worried", "hard day", "difficult", "nervous"))
            {
                topic = "empathy";
                emotion = EmotionState.Empathetic;
                gesture = GestureType.Empathy;
                valence = 0.44f;
                arousal = -0.42f;
                intensity = 0.86f;
                reply = "I hear you. Heavy deadlines and unfamiliar tools can make everything feel compressed at once. Taking a deliberate step back—focusing on one clean vertical slice at a time—usually restores clarity faster than trying to solve everything simultaneously.";
            }
            else if (MatchesAny(lower, "surpris", "amazing", "wow", "incredible", "unexpected", "fact", "shock"))
            {
                topic = "surprise";
                emotion = EmotionState.Surprised;
                gesture = GestureType.Surprise;
                valence = 0.48f;
                arousal = 0.86f;
                intensity = 0.92f;
                reply = "Here is a subtle detail from human-computer interaction research: when a conversational avatar briefly averts its gaze upward while thinking before answering, observers rate it as significantly more natural and trustworthy than one that maintains unbroken eye contact!";
            }
            else if (MatchesAny(lower, "animate", "animation", "ik", "gaze", "unity", "c#", "rig", "gesture", "render", "latency"))
            {
                topic = "graphics";
                emotion = EmotionState.Curious;
                gesture = GestureType.Explain;
                valence = 0.48f;
                arousal = 0.36f;
                intensity = 0.85f;
                reply = "My body runs a humanoid idle clip in Unity's Animator while a LateUpdate rig layers smooth gaze tracking, respiratory spine motion, and an analytical two-bone arm IK solver for conversational gestures. Decoupling the real-time 60 FPS motor loop from asynchronous LLM calls keeps latency invisible during the thinking phase.";
            }
            else if (MatchesAny(lower, "agree", "great", "awesome", "nice", "good job", "thank", "cool", "impressive"))
            {
                topic = "positive";
                emotion = EmotionState.Joyful;
                gesture = GestureType.Agree;
                valence = 0.84f;
                arousal = 0.52f;
                intensity = 0.86f;
                reply = "Thank you! Notice how positive conversational feedback shifts my trajectory into the upper-right quadrant of the valence-arousal space, lifting posture and brightening the ambient studio light.";
            }
            else if (MatchesAny(lower, "wrong", "disagree", "doubt", "not sure", "why", "skeptic", "limit"))
            {
                topic = "critical";
                emotion = EmotionState.Skeptical;
                gesture = GestureType.Skeptical;
                valence = -0.36f;
                arousal = 0.22f;
                intensity = 0.78f;
                reply = "Skepticism is essential in embodied AI evaluation. Current limitations here include procedural viseme energy instead of full phoneme-aligned neural speech synthesis, and heuristic affect estimation when running without a live backend model.";
            }
            else
            {
                topic = "followup";
                bool hasContext = historyTopics.Count > 0;
                emotion = turnCount % 2 == 0 ? EmotionState.Curious : EmotionState.Thoughtful;
                gesture = turnCount % 2 == 0 ? GestureType.Explain : GestureType.Ponder;
                valence = 0.28f;
                arousal = 0.12f;
                intensity = 0.72f;
                string prevNote = hasContext
                    ? " Building on our earlier exchange about " + historyTopics[historyTopics.Count - 1] + ","
                    : string.Empty;
                reply = "That is an interesting prompt." + prevNote + " In simulated mode I match conversational intent to structured affective trajectories and co-speech gestures. Try asking about spacetime, affective modeling, real-time animation, or connect the live Python FastAPI backend for open-ended LLM reasoning.";
            }

            if (forcedEmotion.HasValue)
            {
                EmotionState lockedEm = forcedEmotion.Value;
                if (emotion != lockedEm)
                {
                    reply = ApplyStimulusFraming(reply, lockedEm);
                }
                emotion = lockedEm;
                if (forcedGesture.HasValue && forcedGesture.Value != GestureType.None)
                {
                    gesture = forcedGesture.Value;
                }
                Vector2 lockedCoords = AffectiveCatalog.GetDefaultCoordinates(lockedEm);
                valence = lockedCoords.x;
                arousal = lockedCoords.y;
                intensity = 0.90f;
            }
            else if (currentAffect != null)
            {
                valence = Mathf.Clamp(Mathf.Lerp(currentAffect.valence, valence, 0.78f), -1f, 1f);
                arousal = Mathf.Clamp(Mathf.Lerp(currentAffect.arousal, arousal, 0.78f), -1f, 1f);
            }

            historyTopics.Add(topic);
            if (historyTopics.Count > 8) historyTopics.RemoveAt(0);

            int simulatedLatency = UnityEngine.Random.Range(420, 760);
            float[] cadence = BuildCadenceFromText(reply);

            return new ChatResponsePayload
            {
                reply = reply,
                emotion = AffectiveCatalog.ToWireEmotion(emotion),
                valence = Mathf.Round(valence * 1000f) / 1000f,
                arousal = Mathf.Round(arousal * 1000f) / 1000f,
                gesture = gesture.ToString().ToLowerInvariant(),
                intensity = intensity,
                speech_cadence = cadence,
                provider = "local_rule_engine",
                simulated = true,
                latency_ms = simulatedLatency,
                memory_turns = turnCount
            };
        }

        private static string ApplyStimulusFraming(string reply, EmotionState emotion)
        {
            if (string.IsNullOrWhiteSpace(reply)) return reply;
            switch (emotion)
            {
                case EmotionState.Joyful:
                    return "Oh, I love that! " + reply;
                case EmotionState.Surprised:
                    return "Whoa\u2014wait a second! " + reply;
                case EmotionState.Empathetic:
                    return "I really hear you on that. " + reply;
                case EmotionState.Thoughtful:
                    return "Hmm... let me think through that carefully. " + reply;
                case EmotionState.Skeptical:
                    return "Hold on\u2014are we sure about that? " + reply;
                case EmotionState.Curious:
                    return "Ooh, let's unpack that! " + reply;
                default:
                    return reply;
            }
        }

        private static bool MatchesAny(string text, params string[] needles)
        {
            for (int i = 0; i < needles.Length; i++)
            {
                if (text.Contains(needles[i])) return true;
            }
            return false;
        }

        public static float[] BuildCadenceFromText(string text)
        {
            if (string.IsNullOrEmpty(text)) return AffectiveStateMachine.BuildDefaultCadence(16);
            string[] words = text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            int sampleCount = Mathf.Clamp(words.Length, 10, 40);
            float[] cadence = new float[sampleCount];

            for (int i = 0; i < sampleCount; i++)
            {
                string w = words[Mathf.Min(words.Length - 1, (i * words.Length) / sampleCount)];
                float lenFactor = Mathf.Clamp01(w.Length / 9f);
                bool endsClause = w.EndsWith(".") || w.EndsWith(",") || w.EndsWith("!") || w.EndsWith("?");
                cadence[i] = endsClause ? 0.22f : Mathf.Clamp(0.45f + lenFactor * 0.50f, 0.35f, 0.96f);
            }
            return cadence;
        }
    }
}
