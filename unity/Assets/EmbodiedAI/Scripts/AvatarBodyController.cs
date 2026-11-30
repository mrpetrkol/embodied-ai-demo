using UnityEngine;
using UnityEngine.InputSystem;

namespace Eidos
{
    public class AvatarBodyController : MonoBehaviour
    {
        public AffectiveStateMachine StateMachine;
        public AvatarFacialRig FacialRig;
        public Camera MainCamera;

        private Transform spine;
        private Transform chest;
        private Transform upperChest;
        private Transform neck;
        private Transform head;

        private Transform leftShoulder;
        private Transform leftUpperArm;
        private Transform leftLowerArm;
        private Transform leftHand;

        private Transform rightShoulder;
        private Transform rightUpperArm;
        private Transform rightLowerArm;
        private Transform rightHand;

        private float leftUpperLen = 0.28f;
        private float leftLowerLen = 0.26f;
        private float rightUpperLen = 0.28f;
        private float rightLowerLen = 0.26f;

        private Vector2 smoothedGaze = Vector2.zero;
        private float breathPhase = 0f;
        private float smoothedLeftIkWeight = 0f;
        private float smoothedRightIkWeight = 0f;
        private Vector3 smoothedLeftHandTarget;
        private Vector3 smoothedRightHandTarget;

        private void Start()
        {
            if (MainCamera == null) MainCamera = Camera.main;
            CacheBones();
        }

        private void CacheBones()
        {
            spine = transform.Find("Skeleton/Hips/Spine");
            chest = transform.Find("Skeleton/Hips/Spine/Chest");
            upperChest = transform.Find("Skeleton/Hips/Spine/Chest/UpperChest");
            neck = transform.Find("Skeleton/Hips/Spine/Chest/UpperChest/Neck");
            head = transform.Find("Skeleton/Hips/Spine/Chest/UpperChest/Neck/Head");

            leftShoulder = transform.Find("Skeleton/Hips/Spine/Chest/UpperChest/Left_Shoulder");
            leftUpperArm = transform.Find("Skeleton/Hips/Spine/Chest/UpperChest/Left_Shoulder/Left_UpperArm");
            leftLowerArm = transform.Find("Skeleton/Hips/Spine/Chest/UpperChest/Left_Shoulder/Left_UpperArm/Left_LowerArm");
            leftHand = transform.Find("Skeleton/Hips/Spine/Chest/UpperChest/Left_Shoulder/Left_UpperArm/Left_LowerArm/Left_Hand");

            rightShoulder = transform.Find("Skeleton/Hips/Spine/Chest/UpperChest/Right_Shoulder");
            rightUpperArm = transform.Find("Skeleton/Hips/Spine/Chest/UpperChest/Right_Shoulder/Right_UpperArm");
            rightLowerArm = transform.Find("Skeleton/Hips/Spine/Chest/UpperChest/Right_Shoulder/Right_UpperArm/Right_LowerArm");
            rightHand = transform.Find("Skeleton/Hips/Spine/Chest/UpperChest/Right_Shoulder/Right_UpperArm/Right_LowerArm/Right_Hand");

            if (leftUpperArm != null && leftLowerArm != null && leftHand != null)
            {
                leftUpperLen = Vector3.Distance(leftUpperArm.position, leftLowerArm.position);
                leftLowerLen = Vector3.Distance(leftLowerArm.position, leftHand.position);
                smoothedLeftHandTarget = leftHand.position;
            }
            if (rightUpperArm != null && rightLowerArm != null && rightHand != null)
            {
                rightUpperLen = Vector3.Distance(rightUpperArm.position, rightLowerArm.position);
                rightLowerLen = Vector3.Distance(rightLowerArm.position, rightHand.position);
                smoothedRightHandTarget = rightHand.position;
            }
        }

        private void LateUpdate()
        {
            if (StateMachine == null || head == null || upperChest == null) return;

            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            float arousal = StateMachine.Arousal;
            float valence = StateMachine.Valence;
            float gw = StateMachine.GestureWeight;
            float ge = StateMachine.GestureElapsed;
            float speech = StateMachine.SpeechEnergy;
            GestureType gesture = StateMachine.ActiveGesture;

            breathPhase += dt * (1.55f + Mathf.Max(0f, arousal) * 0.65f);
            float breath = Mathf.Sin(breathPhase);

            Vector2 pointerNorm = ReadNormalizedPointer();
            Vector2 gazeGoal = pointerNorm;
            if (StateMachine.Phase == AgentPhase.Thinking)
            {
                gazeGoal = new Vector2(-0.55f, 0.35f);
            }
            smoothedGaze = Vector2.Lerp(smoothedGaze, gazeGoal, 1f - Mathf.Exp(-5.5f * dt));

            if (FacialRig != null)
            {
                FacialRig.SetGazeTarget(smoothedGaze);
            }

            float spinePitch = breath * 1.4f - valence * 2.5f;
            float spineYaw = Mathf.Sin(Time.time * 0.55f) * 1.6f;
            float spineRoll = Mathf.Sin(Time.time * 0.42f) * 1.1f;

            float headPitch = -smoothedGaze.y * 12f + breath * 0.9f;
            float headYaw = -smoothedGaze.x * 22f;
            float headRoll = 0f;

            if (gesture == GestureType.Agree)
            {
                float nod = Mathf.Sin(ge * 6.8f) * gw * 11f;
                headPitch += nod;
                spinePitch += gw * 4.5f;
            }
            else if (gesture == GestureType.Ponder)
            {
                headPitch += -6f * gw;
                headYaw += -12f * gw;
                headRoll += 11f * gw;
                spinePitch += 3.5f * gw;
            }
            else if (gesture == GestureType.Empathy)
            {
                spinePitch += 6.5f * gw;
                headRoll += -10f * gw;
                headPitch += 4f * gw;
            }
            else if (gesture == GestureType.Surprise)
            {
                spinePitch += -7.5f * gw;
                headPitch += -7f * gw;
            }
            else if (gesture == GestureType.Skeptical)
            {
                headRoll += 13f * gw;
                headYaw += 9f * gw;
                headPitch += -3f * gw;
            }
            else if (gesture == GestureType.Greet)
            {
                headRoll += -6f * gw;
                headPitch += Mathf.Sin(ge * 4.2f) * 4.5f * gw;
            }
            else if (gesture == GestureType.Listen)
            {
                spinePitch += 4.2f * gw;
                headRoll += 4.5f * gw;
                headPitch += Mathf.Sin(Time.time * 2.4f) * 2.4f * gw;
            }
            else if (gesture == GestureType.Explain)
            {
                float beat = Mathf.Sin(Time.time * 4.8f) * (0.35f + speech * 0.65f);
                headPitch += beat * 4.2f * gw;
                headYaw += Mathf.Sin(Time.time * 1.9f) * 5.5f * gw;
                spinePitch += 2.5f * gw;
            }

            if (StateMachine.Phase == AgentPhase.Speaking)
            {
                headPitch += Mathf.Sin(Time.time * 9.5f) * speech * 2.4f;
            }

            ApplyRootAlignedOffset(spine, spinePitch * 0.45f, spineYaw * 0.5f, spineRoll * 0.5f);
            ApplyRootAlignedOffset(chest, spinePitch * 0.55f, spineYaw * 0.5f, spineRoll * 0.5f);
            ApplyRootAlignedOffset(neck, headPitch * 0.38f, headYaw * 0.38f, headRoll * 0.35f);
            ApplyRootAlignedOffset(head, headPitch * 0.62f, headYaw * 0.62f, headRoll * 0.65f);

            UpdateGesturalArms(dt, gesture, gw, ge, speech, valence, arousal);
        }

        private void UpdateGesturalArms(
            float dt,
            GestureType gesture,
            float gw,
            float ge,
            float speech,
            float valence,
            float arousal)
        {
            if (leftUpperArm == null || rightUpperArm == null) return;

            Vector3 fwd = transform.forward;
            Vector3 right = transform.right;
            Vector3 up = transform.up;
            Vector3 anchor = upperChest.position;

            float leftGoalW = 0f;
            float rightGoalW = 0f;
            Vector3 leftGoalPos = leftHand != null ? leftHand.position : anchor - right * 0.25f;
            Vector3 rightGoalPos = rightHand != null ? rightHand.position : anchor + right * 0.25f;

            Vector3 leftPole = anchor - right * 0.45f - up * 0.28f - fwd * 0.14f;
            Vector3 rightPole = anchor + right * 0.45f - up * 0.28f - fwd * 0.14f;

            float amp = 0.85f + Mathf.Clamp01((arousal + 1f) * 0.5f) * 0.35f;

            if (gesture == GestureType.Greet)
            {
                rightGoalW = gw;
                float waveX = Mathf.Sin(ge * 9.5f) * 0.085f;
                float waveY = Mathf.Cos(ge * 9.5f) * 0.025f;
                rightGoalPos = anchor + right * (0.28f + waveX) + up * (0.31f + waveY) + fwd * 0.24f;
                rightPole = anchor + right * 0.42f - up * 0.06f + fwd * 0.04f;
            }
            else if (gesture == GestureType.Ponder)
            {
                rightGoalW = gw;
                float micro = Mathf.Sin(Time.time * 2.1f) * 0.010f;
                rightGoalPos = head.position - up * 0.055f + fwd * 0.115f + right * (0.048f + micro);
                rightPole = anchor + right * 0.34f - up * 0.18f + fwd * 0.18f;

                leftGoalW = gw * 0.45f;
                leftGoalPos = anchor - right * 0.14f - up * 0.05f + fwd * 0.22f;
            }
            else if (gesture == GestureType.Explain)
            {
                float energy = 0.28f + speech * 0.72f;
                float beatR = Mathf.Sin(Time.time * 4.4f) * 0.055f * energy * amp;
                float beatL = Mathf.Sin(Time.time * 4.4f + 1.15f) * 0.050f * energy * amp;
                float spread = (0.22f + Mathf.Max(0f, valence) * 0.07f) * amp;

                rightGoalW = gw * 0.92f;
                leftGoalW = gw * 0.82f;
                rightGoalPos = anchor + right * (spread + beatR * 0.5f) + up * (0.04f + beatR) + fwd * (0.30f + energy * 0.06f);
                leftGoalPos = anchor - right * (spread + beatL * 0.5f) + up * (0.02f + beatL) + fwd * (0.28f + energy * 0.05f);
            }
            else if (gesture == GestureType.Agree)
            {
                rightGoalW = gw * 0.72f;
                leftGoalW = gw * 0.60f;
                float bob = Mathf.Sin(ge * 6.8f) * 0.035f;
                rightGoalPos = anchor + right * 0.22f + up * (0.03f + bob) + fwd * 0.27f;
                leftGoalPos = anchor - right * 0.22f + up * (0.01f + bob) + fwd * 0.25f;
            }
            else if (gesture == GestureType.Empathy)
            {
                rightGoalW = gw * 0.92f;
                rightGoalPos = anchor - right * 0.02f + up * 0.10f + fwd * 0.20f;
                rightPole = anchor + right * 0.36f - up * 0.22f + fwd * 0.08f;

                leftGoalW = gw * 0.40f;
                leftGoalPos = anchor - right * 0.20f - up * 0.04f + fwd * 0.22f;
            }
            else if (gesture == GestureType.Surprise)
            {
                rightGoalW = gw;
                leftGoalW = gw;
                rightGoalPos = anchor + right * 0.30f + up * 0.19f + fwd * 0.24f;
                leftGoalPos = anchor - right * 0.30f + up * 0.19f + fwd * 0.24f;
                rightPole = anchor + right * 0.44f - up * 0.12f + fwd * 0.04f;
                leftPole = anchor - right * 0.44f - up * 0.12f + fwd * 0.04f;
            }
            else if (gesture == GestureType.Skeptical)
            {
                rightGoalW = gw * 0.85f;
                rightGoalPos = anchor + right * 0.16f + up * 0.10f + fwd * 0.26f;
                leftGoalW = gw * 0.55f;
                leftGoalPos = anchor - right * 0.06f - up * 0.06f + fwd * 0.21f;
            }
            else if (gesture == GestureType.Listen)
            {
                rightGoalW = gw * 0.32f;
                leftGoalW = gw * 0.32f;
                rightGoalPos = anchor + right * 0.18f - up * 0.12f + fwd * 0.19f;
                leftGoalPos = anchor - right * 0.18f - up * 0.12f + fwd * 0.19f;
            }

            smoothedLeftIkWeight = Mathf.Lerp(smoothedLeftIkWeight, leftGoalW, 1f - Mathf.Exp(-7.5f * dt));
            smoothedRightIkWeight = Mathf.Lerp(smoothedRightIkWeight, rightGoalW, 1f - Mathf.Exp(-7.5f * dt));
            smoothedLeftHandTarget = Vector3.Lerp(smoothedLeftHandTarget, leftGoalPos, 1f - Mathf.Exp(-10f * dt));
            smoothedRightHandTarget = Vector3.Lerp(smoothedRightHandTarget, rightGoalPos, 1f - Mathf.Exp(-10f * dt));

            if (smoothedLeftIkWeight > 0.01f)
            {
                SolveTwoBoneIK(leftUpperArm, leftLowerArm, leftHand, leftUpperLen, leftLowerLen, smoothedLeftHandTarget, leftPole, smoothedLeftIkWeight);
            }
            if (smoothedRightIkWeight > 0.01f)
            {
                SolveTwoBoneIK(rightUpperArm, rightLowerArm, rightHand, rightUpperLen, rightLowerLen, smoothedRightHandTarget, rightPole, smoothedRightIkWeight);
            }
        }

        private void ApplyRootAlignedOffset(Transform bone, float pitchDeg, float yawDeg, float rollDeg)
        {
            if (bone == null) return;
            Quaternion delta =
                Quaternion.AngleAxis(yawDeg, transform.up) *
                Quaternion.AngleAxis(pitchDeg, transform.right) *
                Quaternion.AngleAxis(rollDeg, transform.forward);
            bone.rotation = delta * bone.rotation;
        }

        private static void SolveTwoBoneIK(
            Transform upper,
            Transform lower,
            Transform end,
            float lenA,
            float lenB,
            Vector3 targetPos,
            Vector3 polePos,
            float weight)
        {
            if (upper == null || lower == null || end == null || weight <= 0.001f) return;

            Quaternion origUpperRot = upper.rotation;
            Quaternion origLowerRot = lower.rotation;

            Vector3 rootPos = upper.position;
            Vector3 toTarget = targetPos - rootPos;
            float maxDist = Mathf.Max(0.05f, (lenA + lenB) * 0.985f);
            float minDist = Mathf.Max(0.05f, Mathf.Abs(lenA - lenB) + 0.02f);
            float dist = Mathf.Clamp(toTarget.magnitude, minDist, maxDist);
            Vector3 dir = toTarget.sqrMagnitude > 0.00001f ? toTarget.normalized : Vector3.down;

            Vector3 poleDir = polePos - rootPos;
            Vector3 bendNormal = Vector3.Cross(dir, poleDir);
            if (bendNormal.sqrMagnitude < 0.0001f) bendNormal = Vector3.right;
            bendNormal.Normalize();
            Vector3 bendPlaneAxis = Vector3.Cross(bendNormal, dir).normalized;

            float cosA = Mathf.Clamp((lenA * lenA + dist * dist - lenB * lenB) / (2f * lenA * dist), -1f, 1f);
            float angleA = Mathf.Acos(cosA);

            Vector3 desiredElbowPos = rootPos + dir * (lenA * Mathf.Cos(angleA)) + bendPlaneAxis * (lenA * Mathf.Sin(angleA));

            Vector3 curUpperDir = (lower.position - upper.position).normalized;
            Vector3 newUpperDir = (desiredElbowPos - upper.position).normalized;
            Quaternion upperDelta = Quaternion.FromToRotation(curUpperDir, newUpperDir);
            Quaternion solvedUpperRot = upperDelta * origUpperRot;
            upper.rotation = Quaternion.Slerp(origUpperRot, solvedUpperRot, weight);

            Vector3 curLowerDir = (end.position - lower.position).normalized;
            Vector3 newLowerDir = (targetPos - lower.position).normalized;
            Quaternion lowerDelta = Quaternion.FromToRotation(curLowerDir, newLowerDir);
            Quaternion solvedLowerRot = lowerDelta * lower.rotation;
            lower.rotation = Quaternion.Slerp(origLowerRot, solvedLowerRot, weight);
        }

        private Vector2 ReadNormalizedPointer()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null || Screen.width <= 0 || Screen.height <= 0) return Vector2.zero;
            Vector2 pos = mouse.position.ReadValue();
            float nx = Mathf.Clamp((pos.x / Screen.width - 0.5f) * 2f, -1f, 1f);
            float ny = Mathf.Clamp((pos.y / Screen.height - 0.5f) * 2f, -1f, 1f);
            return new Vector2(nx, ny);
        }
    }
}
