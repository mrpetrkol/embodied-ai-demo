using System.Collections.Generic;
using UnityEngine;

namespace Eidos
{
    public class AffectiveStateMachine : MonoBehaviour
    {
        public EmotionState CurrentEmotion { get; private set; } = EmotionState.Curious;
        public GestureType ActiveGesture { get; private set; } = GestureType.None;
        public AgentPhase Phase { get; private set; } = AgentPhase.Idle;

        public float Valence { get; private set; } = 0.22f;
        public float Arousal { get; private set; } = 0.14f;
        public float Engagement { get; private set; } = 0.65f;
        public float GestureWeight { get; private set; } = 0f;
        public float GestureElapsed { get; private set; } = 0f;
        public float SpeechEnergy { get; private set; } = 0f;
        public float EmotionIntensity { get; private set; } = 0.6f;
        public bool AffectLocked { get; set; } = false;
        public Color CurrentAccentColor { get; private set; } = new Color(0.20f, 0.78f, 1.00f);

        public IReadOnlyList<Vector2> Trajectory => trajectory;

        private float targetValence = 0.22f;
        private float targetArousal = 0.14f;
        private float targetEngagement = 0.65f;
        private Color targetAccentColor = new Color(0.20f, 0.78f, 1.00f);
        private float gestureDuration = 0f;
        private float gestureTargetWeight = 0f;
        private float idleTime = 0f;
        private float stimulusBoostTimer = 0f;

        private float[] speechCadence = new float[0];
        private float speechProgress = 0f;
        private float speechDuration = 1f;
        private float trajectorySampleTimer = 0f;

        private readonly List<Vector2> trajectory = new List<Vector2>(48);
        private const int MaxTrajectoryPoints = 36;

        private void Awake()
        {
            CurrentAccentColor = AffectiveCatalog.GetAccentColor(CurrentEmotion);
            targetAccentColor = CurrentAccentColor;
            trajectory.Add(new Vector2(Valence, Arousal));
        }

        public void SetPhase(AgentPhase phase)
        {
            Phase = phase;
            if (phase == AgentPhase.Listening)
            {
                idleTime = 0f;
                targetEngagement = 0.88f;
                TriggerGesture(GestureType.Listen, 2.2f, 0.65f);
            }
            else if (phase == AgentPhase.Thinking)
            {
                idleTime = 0f;
                targetEngagement = 0.92f;
                if (!AffectLocked)
                {
                    CurrentEmotion = EmotionState.Thoughtful;
                    targetValence = Mathf.Lerp(targetValence, 0.12f, 0.5f);
                    targetArousal = Mathf.Lerp(targetArousal, -0.18f, 0.5f);
                    targetAccentColor = AffectiveCatalog.GetAccentColor(EmotionState.Thoughtful);
                    TriggerGesture(GestureType.Ponder, 4.0f, 0.95f);
                }
            }
            else if (phase == AgentPhase.Idle)
            {
                SpeechEnergy = 0f;
            }
        }

        public void ApplyAffectiveTurn(
            EmotionState emotion,
            float valence,
            float arousal,
            GestureType gesture,
            float intensity,
            float[] cadence,
            float durationSeconds)
        {
            idleTime = 0f;
            CurrentEmotion = emotion;
            EmotionIntensity = Mathf.Clamp01(intensity);
            targetValence = Mathf.Clamp(valence, -1f, 1f);
            targetArousal = Mathf.Clamp(arousal, -1f, 1f);
            targetEngagement = Mathf.Clamp01(0.62f + Mathf.Abs(arousal) * 0.25f + intensity * 0.18f);
            targetAccentColor = AffectiveCatalog.GetAccentColor(emotion);

            speechCadence = cadence != null && cadence.Length > 0 ? cadence : BuildDefaultCadence(20);
            speechDuration = Mathf.Max(0.8f, durationSeconds);
            speechProgress = 0f;

            float gestureSpan = Mathf.Max(2.4f, durationSeconds * 0.92f);
            TriggerGesture(gesture, gestureSpan, Mathf.Clamp(0.65f + intensity * 0.35f, 0.5f, 1f));
        }

        public void TriggerStimulus(EmotionState emotion, GestureType gesture)
        {
            Vector2 coords = AffectiveCatalog.GetDefaultCoordinates(emotion);
            ApplyAffectiveTurn(emotion, coords.x, coords.y, gesture, 0.88f, BuildDefaultCadence(18), 4.2f);
            Phase = AgentPhase.Idle;
            SpeechEnergy = 0f;
            stimulusBoostTimer = 0.85f;
        }

        public void ApplyMidSpeechStimulus(
            EmotionState emotion,
            GestureType gesture,
            float valence,
            float arousal,
            float remainingSeconds)
        {
            idleTime = 0f;
            CurrentEmotion = emotion;
            EmotionIntensity = 0.90f;
            targetValence = Mathf.Clamp(valence, -1f, 1f);
            targetArousal = Mathf.Clamp(arousal, -1f, 1f);
            targetEngagement = Mathf.Clamp01(0.68f + Mathf.Abs(arousal) * 0.25f + 0.16f);
            targetAccentColor = AffectiveCatalog.GetAccentColor(emotion);
            stimulusBoostTimer = 0.85f;
            TriggerGesture(gesture, Mathf.Max(2.2f, remainingSeconds), 0.94f);
        }

        public void TriggerGesture(GestureType gesture, float duration, float strength)
        {
            ActiveGesture = gesture;
            gestureDuration = Mathf.Max(0.5f, duration);
            GestureElapsed = 0f;
            gestureTargetWeight = Mathf.Clamp01(strength);
        }

        public void UpdateSpeechProgress(float normalizedProgress)
        {
            speechProgress = Mathf.Clamp01(normalizedProgress);
        }

        public void BoostSpeechPulse()
        {
            if (Phase == AgentPhase.Speaking)
            {
                SpeechEnergy = Mathf.Clamp01(Mathf.Max(SpeechEnergy, 0.90f));
            }
        }

        public AffectSnapshotPayload CreateSnapshot()
        {
            return new AffectSnapshotPayload
            {
                emotion = AffectiveCatalog.ToWireEmotion(CurrentEmotion),
                valence = Mathf.Round(Valence * 1000f) / 1000f,
                arousal = Mathf.Round(Arousal * 1000f) / 1000f
            };
        }

        public void ResetState()
        {
            CurrentEmotion = EmotionState.Curious;
            Phase = AgentPhase.Idle;
            ActiveGesture = GestureType.None;
            targetValence = 0.22f;
            targetArousal = 0.14f;
            targetEngagement = 0.65f;
            targetAccentColor = AffectiveCatalog.GetAccentColor(CurrentEmotion);
            GestureWeight = 0f;
            gestureTargetWeight = 0f;
            SpeechEnergy = 0f;
            trajectory.Clear();
            trajectory.Add(new Vector2(Valence, Arousal));
        }

        private void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);

            if (Phase == AgentPhase.Idle && !AffectLocked)
            {
                idleTime += dt;
                if (idleTime > 12f)
                {
                    targetValence = Mathf.Lerp(targetValence, 0.18f, dt * 0.15f);
                    targetArousal = Mathf.Lerp(targetArousal, 0.06f, dt * 0.15f);
                    targetEngagement = Mathf.Lerp(targetEngagement, 0.55f, dt * 0.12f);
                }
            }

            if (stimulusBoostTimer > 0f)
            {
                stimulusBoostTimer = Mathf.Max(0f, stimulusBoostTimer - dt);
            }

            float responseRate = stimulusBoostTimer > 0f ? 5.2f : (Phase == AgentPhase.Thinking ? 3.2f : 2.6f);
            float colorRate = stimulusBoostTimer > 0f ? 6.0f : 3.0f;
            Valence = Mathf.Lerp(Valence, targetValence, 1f - Mathf.Exp(-responseRate * dt));
            Arousal = Mathf.Lerp(Arousal, targetArousal, 1f - Mathf.Exp(-responseRate * dt));
            Engagement = Mathf.Lerp(Engagement, targetEngagement, 1f - Mathf.Exp(-2.2f * dt));
            CurrentAccentColor = Color.Lerp(CurrentAccentColor, targetAccentColor, 1f - Mathf.Exp(-colorRate * dt));

            if (ActiveGesture != GestureType.None)
            {
                GestureElapsed += dt;
                float envelope = ComputeGestureEnvelope(GestureElapsed, gestureDuration);
                float goal = envelope * gestureTargetWeight;
                GestureWeight = Mathf.Lerp(GestureWeight, goal, 1f - Mathf.Exp(-7.5f * dt));

                if (GestureElapsed >= gestureDuration && GestureWeight < 0.02f)
                {
                    GestureWeight = 0f;
                    ActiveGesture = GestureType.None;
                }
            }
            else
            {
                GestureWeight = Mathf.Lerp(GestureWeight, 0f, 1f - Mathf.Exp(-5f * dt));
            }

            if (Phase == AgentPhase.Speaking && speechCadence.Length > 0)
            {
                float idxF = speechProgress * (speechCadence.Length - 1);
                int idx0 = Mathf.Clamp(Mathf.FloorToInt(idxF), 0, speechCadence.Length - 1);
                int idx1 = Mathf.Clamp(idx0 + 1, 0, speechCadence.Length - 1);
                float frac = idxF - idx0;
                float baseEnergy = Mathf.Lerp(speechCadence[idx0], speechCadence[idx1], frac);
                float syllablePulse = 0.72f + 0.28f * Mathf.Sin(Time.time * 22f + speechProgress * 18f);
                float targetEnergy = Mathf.Clamp01(baseEnergy * syllablePulse);
                SpeechEnergy = Mathf.Lerp(SpeechEnergy, targetEnergy, 1f - Mathf.Exp(-18f * dt));
            }
            else
            {
                SpeechEnergy = Mathf.Lerp(SpeechEnergy, 0f, 1f - Mathf.Exp(-10f * dt));
            }

            trajectorySampleTimer += dt;
            if (trajectorySampleTimer >= 0.14f)
            {
                trajectorySampleTimer = 0f;
                Vector2 pt = new Vector2(Valence, Arousal);
                if (trajectory.Count == 0 || Vector2.Distance(trajectory[trajectory.Count - 1], pt) > 0.008f)
                {
                    trajectory.Add(pt);
                    if (trajectory.Count > MaxTrajectoryPoints)
                    {
                        trajectory.RemoveAt(0);
                    }
                }
            }
        }

        private static float ComputeGestureEnvelope(float elapsed, float duration)
        {
            if (elapsed <= 0f) return 0f;
            if (elapsed >= duration) return 0f;
            float fadeIn = Mathf.Clamp01(elapsed / 0.35f);
            float fadeOut = Mathf.Clamp01((duration - elapsed) / 0.55f);
            return Mathf.SmoothStep(0f, 1f, Mathf.Min(fadeIn, fadeOut));
        }

        public static float[] BuildDefaultCadence(int count)
        {
            float[] values = new float[Mathf.Max(4, count)];
            for (int i = 0; i < values.Length; i++)
            {
                float t = i / (float)(values.Length - 1);
                float arch = Mathf.Sin(t * Mathf.PI);
                float wave = 0.52f + 0.42f * Mathf.Abs(Mathf.Sin(i * 1.45f + 0.4f));
                values[i] = Mathf.Clamp01(arch * 0.35f + wave * 0.65f);
            }
            return values;
        }
    }
}
