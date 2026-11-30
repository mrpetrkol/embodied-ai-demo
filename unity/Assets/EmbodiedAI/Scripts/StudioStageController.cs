using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Eidos
{
    public class StudioStageController : MonoBehaviour
    {
        public AffectiveStateMachine StateMachine;
        public Camera MainCamera;
        public Light AccentLight;
        public Light RimLight;
        public Transform OuterRing;
        public Transform InnerRing;
        public Renderer StageRingRenderer;
        public Renderer HaloOuterRenderer;
        public Renderer HaloInnerRenderer;
        public Func<bool> IsPointerOverUi;

        private readonly Vector3 defaultFocus = new Vector3(-0.08f, 1.42f, 0f);
        private const float DefaultYaw = 2f;
        private const float DefaultPitch = 3.5f;
        private const float DefaultDistance = 1.66f;

        private float targetYaw = DefaultYaw;
        private float targetPitch = DefaultPitch;
        private float targetDistance = DefaultDistance;

        private float currentYaw = DefaultYaw;
        private float currentPitch = DefaultPitch;
        private float currentDistance = DefaultDistance;
        private bool isDragging = false;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private void Start()
        {
            if (MainCamera == null) MainCamera = Camera.main;
            ApplyCameraTransform();
        }

        public void ResetView()
        {
            targetYaw = DefaultYaw;
            targetPitch = DefaultPitch;
            targetDistance = DefaultDistance;
        }

        private void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            UpdateCameraInput(dt);
            UpdateStageAmbience(dt);
        }

        private void UpdateCameraInput(float dt)
        {
            Mouse mouse = Mouse.current;
            if (mouse != null)
            {
                bool overUi = IsPointerOverUi != null && IsPointerOverUi();
                if (mouse.leftButton.wasPressedThisFrame && !overUi)
                {
                    isDragging = true;
                }
                if (mouse.leftButton.wasReleasedThisFrame)
                {
                    isDragging = false;
                }

                if (isDragging && mouse.leftButton.isPressed)
                {
                    Vector2 delta = mouse.delta.ReadValue();
                    targetYaw += delta.x * 0.22f;
                    targetPitch = Mathf.Clamp(targetPitch - delta.y * 0.16f, -12f, 22f);
                    targetYaw = Mathf.Clamp(targetYaw, -54f, 54f);
                }

                if (!overUi)
                {
                    float scrollY = mouse.scroll.ReadValue().y;
                    if (Mathf.Abs(scrollY) > 0.01f)
                    {
                        float step = Mathf.Sign(scrollY) * 0.12f;
                        targetDistance = Mathf.Clamp(targetDistance - step, 1.12f, 2.75f);
                    }
                }
            }

            float k = 1f - Mathf.Exp(-8f * dt);
            currentYaw = Mathf.Lerp(currentYaw, targetYaw, k);
            currentPitch = Mathf.Lerp(currentPitch, targetPitch, k);
            currentDistance = Mathf.Lerp(currentDistance, targetDistance, k);

            ApplyCameraTransform();
        }

        private void ApplyCameraTransform()
        {
            if (MainCamera == null) return;

            float subtleSway = Mathf.Sin(Time.time * 0.48f) * 0.45f;
            float subtleBob = Mathf.Sin(Time.time * 0.72f) * 0.008f;

            Quaternion orbit = Quaternion.Euler(currentPitch, currentYaw + subtleSway, 0f);
            Vector3 focus = defaultFocus + new Vector3(0f, subtleBob, 0f);
            Vector3 offset = orbit * new Vector3(0f, 0f, -currentDistance);

            MainCamera.transform.position = focus + offset;
            MainCamera.transform.LookAt(focus);
        }

        private void UpdateStageAmbience(float dt)
        {
            if (StateMachine == null) return;

            Color accent = StateMachine.CurrentAccentColor;
            float energy = StateMachine.SpeechEnergy;
            bool thinking = StateMachine.Phase == AgentPhase.Thinking;

            if (AccentLight != null)
            {
                AccentLight.color = Color.Lerp(AccentLight.color, accent, dt * 4f);
                float baseIntensity = thinking ? 2.8f + Mathf.Sin(Time.time * 6f) * 0.6f : 2.1f + energy * 1.1f;
                AccentLight.intensity = Mathf.Lerp(AccentLight.intensity, baseIntensity, dt * 6f);
            }

            if (RimLight != null)
            {
                Color rimGoal = Color.Lerp(new Color(0.45f, 0.74f, 1f), accent, 0.45f);
                RimLight.color = Color.Lerp(RimLight.color, rimGoal, dt * 3f);
            }

            float outerSpeed = thinking ? 28f : (7f + energy * 14f);
            float innerSpeed = thinking ? -44f : (-11f - energy * 18f);

            if (OuterRing != null)
            {
                OuterRing.Rotate(0f, 0f, outerSpeed * dt, Space.Self);
            }
            if (InnerRing != null)
            {
                InnerRing.Rotate(0f, 0f, innerSpeed * dt, Space.Self);
            }

            float glow = thinking ? 1.85f + 0.55f * Mathf.Sin(Time.time * 5.5f) : (1.2f + energy * 0.9f);
            UpdateRingMaterial(StageRingRenderer, accent, glow * 0.9f);
            UpdateRingMaterial(HaloOuterRenderer, accent, glow * 0.85f);
            UpdateRingMaterial(HaloInnerRenderer, Color.Lerp(accent, Color.white, 0.25f), glow * 1.15f);
        }

        private static void UpdateRingMaterial(Renderer rend, Color accent, float intensity)
        {
            if (rend == null) return;
            Material mat = rend.material;
            if (mat == null) return;
            mat.SetColor(BaseColorId, accent);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor(EmissionColorId, accent * intensity);
        }
    }
}
