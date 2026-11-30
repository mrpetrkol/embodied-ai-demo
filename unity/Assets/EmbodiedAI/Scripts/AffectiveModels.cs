using System;
using UnityEngine;

namespace Eidos
{
    public enum EmotionState
    {
        Neutral,
        Curious,
        Joyful,
        Thoughtful,
        Empathetic,
        Surprised,
        Skeptical
    }

    public enum GestureType
    {
        None,
        Greet,
        Explain,
        Ponder,
        Agree,
        Empathy,
        Surprise,
        Skeptical,
        Listen
    }

    public enum AgentPhase
    {
        Idle,
        Listening,
        Thinking,
        Speaking
    }

    public enum TransportMode
    {
        LocalDemo,
        PythonBackend,
        DirectByokLlm
    }

    [Serializable]
    public class AffectSnapshotPayload
    {
        public string emotion;
        public float valence;
        public float arousal;
    }

    [Serializable]
    public class ChatRequestPayload
    {
        public string session_id;
        public string message;
        public AffectSnapshotPayload current_affect;
    }

    [Serializable]
    public class ChatResponsePayload
    {
        public string reply;
        public string emotion;
        public float valence;
        public float arousal;
        public string gesture;
        public float intensity;
        public float[] speech_cadence;
        public string provider;
        public bool simulated;
        public int latency_ms;
        public int memory_turns;
    }

    [Serializable]
    public class HealthResponsePayload
    {
        public string status;
        public string service;
        public bool llm_configured;
        public string model;
        public string mode;
    }

    [Serializable]
    public class DirectLlmMessage
    {
        public string role;
        public string content;
    }

    [Serializable]
    public class DirectLlmResponseFormat
    {
        public string type;
    }

    [Serializable]
    public class DirectLlmRequest
    {
        public string model;
        public DirectLlmMessage[] messages;
        public float temperature;
        public int max_tokens;
        public DirectLlmResponseFormat response_format;
    }

    [Serializable]
    public class DirectLlmChoiceMessage
    {
        public string role;
        public string content;
    }

    [Serializable]
    public class DirectLlmChoice
    {
        public DirectLlmChoiceMessage message;
    }

    [Serializable]
    public class DirectLlmResponse
    {
        public DirectLlmChoice[] choices;
    }

    [Serializable]
    public class DirectLlmStructuredTurn
    {
        public string reply;
        public string emotion;
        public float valence;
        public float arousal;
        public string gesture;
        public float intensity;
    }

    public struct DialogueEntry
    {
        public string Speaker;
        public string Text;
        public EmotionState Emotion;
        public bool IsUser;
        public bool Simulated;
        public int LatencyMs;
    }

    public static class AffectiveCatalog
    {
        public static EmotionState ParseEmotion(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return EmotionState.Neutral;
            switch (raw.Trim().ToLowerInvariant())
            {
                case "curious": return EmotionState.Curious;
                case "joyful":
                case "happy":
                case "excited": return EmotionState.Joyful;
                case "thoughtful":
                case "analytical":
                case "reflective": return EmotionState.Thoughtful;
                case "empathetic":
                case "warm":
                case "compassionate": return EmotionState.Empathetic;
                case "surprised":
                case "amazed": return EmotionState.Surprised;
                case "skeptical":
                case "cautious":
                case "critical": return EmotionState.Skeptical;
                default: return EmotionState.Neutral;
            }
        }

        public static GestureType ParseGesture(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return GestureType.Explain;
            switch (raw.Trim().ToLowerInvariant())
            {
                case "greet":
                case "wave":
                case "wave_greet": return GestureType.Greet;
                case "explain":
                case "open_explain":
                case "present": return GestureType.Explain;
                case "ponder":
                case "ponder_chin":
                case "think": return GestureType.Ponder;
                case "agree":
                case "nod":
                case "nod_agree": return GestureType.Agree;
                case "empathy":
                case "empathy_lean": return GestureType.Empathy;
                case "surprise":
                case "surprised_recoil": return GestureType.Surprise;
                case "skeptical":
                case "skeptical_tilt": return GestureType.Skeptical;
                case "listen": return GestureType.Listen;
                default: return GestureType.Explain;
            }
        }

        public static string ToWireEmotion(EmotionState emotion)
        {
            return emotion.ToString().ToLowerInvariant();
        }

        public static string ToDisplayGesture(GestureType gesture)
        {
            switch (gesture)
            {
                case GestureType.Greet: return "Greeting Wave";
                case GestureType.Explain: return "Open Presentation";
                case GestureType.Ponder: return "Reflective Ponder";
                case GestureType.Agree: return "Affirmative Nod";
                case GestureType.Empathy: return "Empathetic Lean";
                case GestureType.Surprise: return "Alert Recoil";
                case GestureType.Skeptical: return "Skeptical Tilt";
                case GestureType.Listen: return "Attentive Listening";
                default: return "Idle Posture";
            }
        }

        public static Color GetAccentColor(EmotionState emotion)
        {
            switch (emotion)
            {
                case EmotionState.Curious: return new Color(0.20f, 0.78f, 1.00f);
                case EmotionState.Joyful: return new Color(1.00f, 0.74f, 0.24f);
                case EmotionState.Thoughtful: return new Color(0.56f, 0.48f, 1.00f);
                case EmotionState.Empathetic: return new Color(0.24f, 0.88f, 0.68f);
                case EmotionState.Surprised: return new Color(1.00f, 0.42f, 0.56f);
                case EmotionState.Skeptical: return new Color(0.70f, 0.78f, 0.96f);
                default: return new Color(0.28f, 0.66f, 0.96f);
            }
        }

        public static Vector2 GetDefaultCoordinates(EmotionState emotion)
        {
            switch (emotion)
            {
                case EmotionState.Curious: return new Vector2(0.45f, 0.42f);
                case EmotionState.Joyful: return new Vector2(0.82f, 0.65f);
                case EmotionState.Thoughtful: return new Vector2(0.18f, -0.28f);
                case EmotionState.Empathetic: return new Vector2(0.52f, -0.35f);
                case EmotionState.Surprised: return new Vector2(0.25f, 0.88f);
                case EmotionState.Skeptical: return new Vector2(-0.42f, 0.18f);
                default: return new Vector2(0.12f, 0.05f);
            }
        }
    }
}
