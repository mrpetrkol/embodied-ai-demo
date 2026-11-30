using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace Eidos
{
    public class WebVoiceBridge : MonoBehaviour
    {
        public bool VoiceEnabled { get; set; } = true;
        public EmotionState LastEmotion { get; private set; } = EmotionState.Neutral;
        public float LastRate { get; private set; } = 1f;
        public float LastPitch { get; private set; } = 1f;
        public float LastVolume { get; private set; } = 0.92f;
        public string LastSpokenText { get; private set; } = string.Empty;
        public int SpeakCallCount { get; private set; } = 0;

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")]
        private static extern void EidosInitVoice();

        [DllImport("__Internal")]
        private static extern void EidosSpeak(
            string text,
            string emotion,
            float rate,
            float pitch,
            float volume,
            string targetObjectName,
            string ttsUrl,
            string apiKey);

        [DllImport("__Internal")]
        private static extern void EidosStopSpeech();

        [DllImport("__Internal")]
        private static extern void EidosHideAudioPrompt();
#endif

        private void Start()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            EidosInitVoice();
#endif
        }

        public static void GetEmotionProsody(
            EmotionState emotion,
            float valence,
            float arousal,
            out float rate,
            out float pitch,
            out float volume)
        {
            switch (emotion)
            {
                case EmotionState.Surprised:
                    rate = 1.24f;
                    pitch = 1.48f;
                    volume = 1.00f;
                    break;
                case EmotionState.Joyful:
                    rate = 1.15f;
                    pitch = 1.30f;
                    volume = 1.00f;
                    break;
                case EmotionState.Curious:
                    rate = 1.06f;
                    pitch = 1.14f;
                    volume = 0.95f;
                    break;
                case EmotionState.Empathetic:
                    rate = 0.82f;
                    pitch = 0.84f;
                    volume = 0.78f;
                    break;
                case EmotionState.Thoughtful:
                    rate = 0.79f;
                    pitch = 0.75f;
                    volume = 0.85f;
                    break;
                case EmotionState.Skeptical:
                    rate = 0.86f;
                    pitch = 0.68f;
                    volume = 0.88f;
                    break;
                default:
                    rate = 1.00f;
                    pitch = 1.00f;
                    volume = 0.92f;
                    break;
            }

            Vector2 baseCoords = AffectiveCatalog.GetDefaultCoordinates(emotion);
            float dValence = valence - baseCoords.x;
            float dArousal = arousal - baseCoords.y;
            rate = Mathf.Clamp(rate + dArousal * 0.08f, 0.72f, 1.38f);
            pitch = Mathf.Clamp(pitch + dValence * 0.08f + dArousal * 0.05f, 0.60f, 1.65f);
            volume = Mathf.Clamp(volume, 0.70f, 1.00f);
        }

        public static float EstimateSpeechDuration(string text, float rate)
        {
            if (string.IsNullOrEmpty(text)) return 0.5f;
            float safeRate = Mathf.Clamp(rate, 0.70f, 1.40f);
            int breaks = 0;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c == '.' || c == '!' || c == '?' || c == ';' || c == ',' || c == '\u2014')
                {
                    breaks++;
                }
            }
            return (text.Length / (13.2f * safeRate)) + (breaks * 0.24f);
        }

        public static string ResolveOpenAiTtsUrl(string chatEndpoint)
        {
            if (string.IsNullOrWhiteSpace(chatEndpoint)) return string.Empty;
            if (chatEndpoint.IndexOf("api.openai.com", StringComparison.OrdinalIgnoreCase) < 0)
            {
                return string.Empty;
            }
            return "https://api.openai.com/v1/audio/speech";
        }

        public bool Speak(
            string text,
            EmotionState emotion,
            float valence,
            float arousal,
            string neuralEndpoint = "",
            string neuralApiKey = "")
        {
            if (!VoiceEnabled || string.IsNullOrWhiteSpace(text)) return false;

            GetEmotionProsody(emotion, valence, arousal, out float rate, out float pitch, out float volume);
            LastEmotion = emotion;
            LastRate = rate;
            LastPitch = pitch;
            LastVolume = volume;
            LastSpokenText = text;
            SpeakCallCount++;

            string ttsUrl = !string.IsNullOrWhiteSpace(neuralApiKey)
                ? ResolveOpenAiTtsUrl(neuralEndpoint)
                : string.Empty;
            string wireEmotion = AffectiveCatalog.ToWireEmotion(emotion);

#if UNITY_WEBGL && !UNITY_EDITOR
            EidosSpeak(
                text,
                wireEmotion,
                rate,
                pitch,
                volume,
                gameObject.name,
                ttsUrl,
                string.IsNullOrEmpty(ttsUrl) ? string.Empty : neuralApiKey.Trim());
            return true;
#else
            return false;
#endif
        }

        public void Stop()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            EidosStopSpeech();
#endif
        }

        public void HideAudioUnlockPrompt()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            EidosHideAudioPrompt();
#endif
        }
    }
}
