using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace Eidos
{
    [Serializable]
    public class ByokExternalConfigPayload
    {
        public string endpoint;
        public string model;
        public string api_key;
    }

    [Serializable]
    public class DomFieldEventPayload
    {
        public string field_id;
        public string value;
    }

    public class WebDomBridge : MonoBehaviour
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")]
        private static extern void EidosOpenByokModal(string endpoint, string model, string apiKey);

        [DllImport("__Internal")]
        private static extern void EidosCloseByokModal();

        [DllImport("__Internal")]
        private static extern void EidosOpenDomField(
            string fieldId,
            string currentValue,
            string placeholder,
            float xPct,
            float yPct,
            float wPct,
            float hPct,
            int submitOnEnter);

        [DllImport("__Internal")]
        private static extern void EidosCloseDomField();
#endif

        public bool IsWebRuntime
        {
            get
            {
#if UNITY_WEBGL && !UNITY_EDITOR
                return true;
#else
                return false;
#endif
            }
        }

        private void Start()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            WebGLInput.captureAllKeyboardInput = false;
#endif
        }

        public bool OpenByokModal(string endpoint, string model, string apiKey)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            EidosOpenByokModal(endpoint ?? string.Empty, model ?? string.Empty, apiKey ?? string.Empty);
            return true;
#else
            return false;
#endif
        }

        public void CloseByokModal()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            EidosCloseByokModal();
#endif
        }

        public bool OpenDomField(
            string fieldId,
            string currentValue,
            string placeholder,
            Rect normalizedRect,
            bool submitOnEnter)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            EidosOpenDomField(
                fieldId ?? string.Empty,
                currentValue ?? string.Empty,
                placeholder ?? string.Empty,
                normalizedRect.x,
                normalizedRect.y,
                normalizedRect.width,
                normalizedRect.height,
                submitOnEnter ? 1 : 0);
            return true;
#else
            return false;
#endif
        }

        public void CloseDomField()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            EidosCloseDomField();
#endif
        }
    }
}
