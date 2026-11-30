using System.Runtime.InteropServices;
using UnityEngine;

namespace Eidos
{
    public class WebVoiceBridge : MonoBehaviour
    {
        public bool VoiceEnabled { get; set; } = true;

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")]
        private static extern void EidosInitVoice();

        [DllImport("__Internal")]
        private static extern void EidosSpeak(string text, float rate, float pitch, string targetObjectName);

        [DllImport("__Internal")]
        private static extern void EidosStopSpeech();
#endif

        private void Start()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            EidosInitVoice();
#endif
        }

        public bool Speak(string text, float valence, float arousal)
        {
            if (!VoiceEnabled || string.IsNullOrWhiteSpace(text)) return false;

            float rate = Mathf.Clamp(0.98f + arousal * 0.14f, 0.84f, 1.16f);
            float pitch = Mathf.Clamp(1.00f + valence * 0.10f + arousal * 0.06f, 0.88f, 1.16f);

#if UNITY_WEBGL && !UNITY_EDITOR
            EidosSpeak(text, rate, pitch, gameObject.name);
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
    }
}
