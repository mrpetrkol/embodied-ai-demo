using UnityEngine;

namespace Eidos
{
    public class AvatarFacialRig : MonoBehaviour
    {
        public AffectiveStateMachine StateMachine;
        public Transform HeadBone;
        public Transform UpperChestBone;
        public Mesh SphereMesh;
        public Mesh CylinderMesh;
        public Mesh CapsuleMesh;
        public Shader LitShader;
        private Transform rigRoot;
        private Transform leftEyeRoot;
        private Transform rightEyeRoot;
        private Transform leftEyeOuter;
        private Transform rightEyeOuter;
        private Transform leftPupil;
        private Transform rightPupil;
        private Transform leftHappyMask;
        private Transform rightHappyMask;
        private Transform leftBrow;
        private Transform rightBrow;
        private Transform[] mouthBars;
        private Transform chestCore;
        private Transform chestOuterRing;

        private Material visorMaterial;
        private Material maskMaterial;
        private Material eyeHaloMaterial;
        private Material pupilMaterial;
        private Material browMaterial;
        private Material mouthMaterial;
        private Material chestCoreMaterial;

        private float blinkTimer = 2.6f;
        private float blinkProgress = 0f;
        private bool isBlinking = false;
        private bool doubleBlinkQueued = false;

        private Vector2 currentGaze = Vector2.zero;
        private Vector2 targetGaze = Vector2.zero;
        private float saccadeTimer = 1.4f;
        private Vector2 saccadeOffset = Vector2.zero;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");
        private static readonly int MetallicId = Shader.PropertyToID("_Metallic");

        private void Start()
        {
            ResolveBones();
            BuildFacialAssembly();
        }

        public void SetGazeTarget(Vector2 normalizedLook)
        {
            targetGaze = new Vector2(
                Mathf.Clamp(normalizedLook.x, -1f, 1f),
                Mathf.Clamp(normalizedLook.y, -1f, 1f)
            );
        }

        private void ResolveBones()
        {
            if (HeadBone == null)
            {
                HeadBone = transform.Find("Skeleton/Hips/Spine/Chest/UpperChest/Neck/Head");
            }
            if (UpperChestBone == null)
            {
                UpperChestBone = transform.Find("Skeleton/Hips/Spine/Chest/UpperChest");
            }
        }

        private void BuildFacialAssembly()
        {
            if (HeadBone == null) return;

            Transform existing = HeadBone.Find("EidosVisorRig");
            if (existing != null) Destroy(existing.gameObject);

            Shader litShader = LitShader != null ? LitShader : Shader.Find("Universal Render Pipeline/Lit");
            if (litShader == null) litShader = Shader.Find("Standard");
            visorMaterial = CreateMaterial(litShader, new Color(0.018f, 0.025f, 0.042f, 1f), 0.96f, 0.30f, Color.black);
            maskMaterial = CreateMaterial(litShader, new Color(0.016f, 0.022f, 0.038f, 1f), 0.92f, 0.25f, Color.black);

            Color initialAccent = new Color(0.22f, 0.80f, 1.0f);
            eyeHaloMaterial = CreateMaterial(litShader, initialAccent, 0.4f, 0.1f, initialAccent * 2.5f);
            pupilMaterial = CreateMaterial(litShader, Color.white, 0.95f, 0.0f, Color.white * 3.4f);
            browMaterial = CreateMaterial(litShader, initialAccent, 0.45f, 0.1f, initialAccent * 1.85f);
            mouthMaterial = CreateMaterial(litShader, initialAccent, 0.4f, 0.1f, initialAccent * 2.0f);
            chestCoreMaterial = CreateMaterial(litShader, initialAccent, 0.8f, 0.2f, initialAccent * 2.6f);

            GameObject rootGo = new GameObject("EidosVisorRig");
            rigRoot = rootGo.transform;
            rigRoot.SetParent(HeadBone, false);
            rigRoot.localPosition = new Vector3(0f, 0.044f, 0.088f);
            rigRoot.localRotation = Quaternion.identity;

            GameObject visorShell = CreatePrimitiveNoCollider(PrimitiveType.Sphere, "VisorShell", rigRoot, visorMaterial);
            visorShell.transform.localPosition = Vector3.zero;
            visorShell.transform.localScale = new Vector3(0.146f, 0.168f, 0.068f);

            leftEyeRoot = CreateEye("LeftEye", new Vector3(0.0285f, 0.019f, 0.0315f), 15f, out leftEyeOuter, out leftPupil, out leftHappyMask);
            rightEyeRoot = CreateEye("RightEye", new Vector3(-0.0285f, 0.019f, 0.0315f), -15f, out rightEyeOuter, out rightPupil, out rightHappyMask);

            leftBrow = CreateBrow("LeftBrow", new Vector3(0.0285f, 0.041f, 0.0295f), 15f);
            rightBrow = CreateBrow("RightBrow", new Vector3(-0.0285f, 0.041f, 0.0295f), -15f);

            mouthBars = new Transform[7];
            for (int i = 0; i < mouthBars.Length; i++)
            {
                float norm = (i - 3f) / 3f;
                GameObject bar = CreatePrimitiveNoCollider(PrimitiveType.Capsule, "MouthBar_" + i, rigRoot, mouthMaterial);
                float curveZ = 0.0342f - norm * norm * 0.0036f;
                bar.transform.localPosition = new Vector3(norm * 0.027f, -0.024f, curveZ);
                bar.transform.localScale = new Vector3(0.0042f, 0.0024f, 0.0030f);
                mouthBars[i] = bar.transform;
            }

            BuildChestResonator(litShader);
        }

        private Transform CreateEye(
            string name,
            Vector3 localPos,
            float yawDeg,
            out Transform outerOut,
            out Transform pupilOut,
            out Transform happyMaskOut)
        {
            GameObject eyeRoot = new GameObject(name);
            eyeRoot.transform.SetParent(rigRoot, false);
            eyeRoot.transform.localPosition = localPos;
            eyeRoot.transform.localRotation = Quaternion.Euler(-4f, yawDeg, 0f);

            GameObject outer = CreatePrimitiveNoCollider(PrimitiveType.Sphere, name + "_Iris", eyeRoot.transform, eyeHaloMaterial);
            outer.transform.localPosition = Vector3.zero;
            outer.transform.localScale = new Vector3(0.0225f, 0.0215f, 0.0055f);
            outerOut = outer.transform;

            GameObject pupil = CreatePrimitiveNoCollider(PrimitiveType.Sphere, name + "_Pupil", eyeRoot.transform, pupilMaterial);
            pupil.transform.localPosition = new Vector3(0f, 0f, 0.0026f);
            pupil.transform.localScale = new Vector3(0.0105f, 0.0105f, 0.0042f);
            pupilOut = pupil.transform;

            GameObject happyMask = CreatePrimitiveNoCollider(PrimitiveType.Sphere, name + "_HappyMask", eyeRoot.transform, maskMaterial);
            happyMask.transform.localPosition = new Vector3(0f, -0.022f, 0.0030f);
            happyMask.transform.localScale = new Vector3(0.025f, 0.018f, 0.0052f);
            happyMaskOut = happyMask.transform;

            return eyeRoot.transform;
        }

        private Transform CreateBrow(string name, Vector3 localPos, float yawDeg)
        {
            GameObject holder = new GameObject(name);
            holder.transform.SetParent(rigRoot, false);
            holder.transform.localPosition = localPos;
            holder.transform.localRotation = Quaternion.Euler(-6f, yawDeg, 0f);

            GameObject capsule = CreatePrimitiveNoCollider(PrimitiveType.Capsule, name + "_Bar", holder.transform, browMaterial);
            capsule.transform.localPosition = Vector3.zero;
            capsule.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            capsule.transform.localScale = new Vector3(0.0036f, 0.0135f, 0.0036f);
            return holder.transform;
        }

        private void BuildChestResonator(Shader litShader)
        {
            if (UpperChestBone == null) return;
            Transform existing = UpperChestBone.Find("EidosChestCore");
            if (existing != null) Destroy(existing.gameObject);

            GameObject coreAnchor = new GameObject("EidosChestCore");
            coreAnchor.transform.SetParent(UpperChestBone, false);
            coreAnchor.transform.localPosition = new Vector3(0f, 0.078f, 0.149f);
            coreAnchor.transform.localRotation = Quaternion.Euler(2f, 0f, 0f);

            Material bezelMat = CreateMaterial(litShader, new Color(0.06f, 0.08f, 0.12f, 1f), 0.82f, 0.78f, Color.black);
            GameObject outerRing = CreatePrimitiveNoCollider(PrimitiveType.Cylinder, "CoreBezel", coreAnchor.transform, bezelMat);
            outerRing.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            outerRing.transform.localScale = new Vector3(0.062f, 0.0065f, 0.062f);
            chestOuterRing = outerRing.transform;

            GameObject core = CreatePrimitiveNoCollider(PrimitiveType.Sphere, "CoreNode", coreAnchor.transform, chestCoreMaterial);
            core.transform.localPosition = new Vector3(0f, 0f, 0.0042f);
            core.transform.localScale = new Vector3(0.036f, 0.036f, 0.012f);
            chestCore = core.transform;
        }

        private void Update()
        {
            if (rigRoot == null || StateMachine == null) return;

            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            UpdateBlink(dt);
            UpdateGaze(dt);
            UpdateExpressions(dt);
            UpdateMouth();
            UpdateMaterials();
        }

        private void UpdateBlink(float dt)
        {
            if (!isBlinking)
            {
                blinkTimer -= dt;
                if (blinkTimer <= 0f)
                {
                    isBlinking = true;
                    blinkProgress = 0f;
                    doubleBlinkQueued = Random.value < 0.18f;
                }
            }
            else
            {
                blinkProgress += dt / 0.16f;
                if (blinkProgress >= 1f)
                {
                    isBlinking = false;
                    blinkProgress = 0f;
                    blinkTimer = doubleBlinkQueued ? 0.13f : Random.Range(2.6f, 5.1f);
                    doubleBlinkQueued = false;
                }
            }
        }

        private void UpdateGaze(float dt)
        {
            saccadeTimer -= dt;
            if (saccadeTimer <= 0f)
            {
                saccadeTimer = Random.Range(0.9f, 2.4f);
                saccadeOffset = new Vector2(Random.Range(-0.14f, 0.14f), Random.Range(-0.08f, 0.08f));
            }

            Vector2 goal = targetGaze + saccadeOffset;
            if (StateMachine.Phase == AgentPhase.Thinking)
            {
                goal = new Vector2(-0.62f, 0.54f) + saccadeOffset * 0.5f;
            }

            currentGaze = Vector2.Lerp(currentGaze, goal, 1f - Mathf.Exp(-11f * dt));

            Vector3 pupilOffset = new Vector3(-currentGaze.x * 0.0046f, currentGaze.y * 0.0034f, 0.0028f);
            if (leftPupil != null) leftPupil.localPosition = pupilOffset;
            if (rightPupil != null) rightPupil.localPosition = pupilOffset;
        }

        private void UpdateExpressions(float dt)
        {
            float valence = StateMachine.Valence;
            float arousal = StateMachine.Arousal;
            EmotionState emotion = StateMachine.CurrentEmotion;

            float blinkCurve = isBlinking ? Mathf.Sin(blinkProgress * Mathf.PI) : 0f;

            float targetEyeScaleX = 1.0f;
            float targetEyeScaleY = 1.0f;
            float targetHappyMaskY = -0.025f;
            float leftEyeTilt = 0f;
            float rightEyeTilt = 0f;

            if (emotion == EmotionState.Surprised)
            {
                targetEyeScaleX = 1.14f;
                targetEyeScaleY = 1.24f;
            }
            else if (emotion == EmotionState.Joyful)
            {
                targetEyeScaleX = 1.08f;
                targetEyeScaleY = 0.96f;
                targetHappyMaskY = Mathf.Lerp(-0.022f, -0.0115f, Mathf.Clamp01(valence));
            }
            else if (emotion == EmotionState.Curious)
            {
                targetEyeScaleX = 1.04f;
                targetEyeScaleY = 1.06f;
                targetHappyMaskY = Mathf.Lerp(-0.024f, -0.0155f, Mathf.Clamp01(valence));
            }
            else if (emotion == EmotionState.Thoughtful)
            {
                targetEyeScaleY = 0.80f;
                leftEyeTilt = -5f;
                rightEyeTilt = 5f;
            }
            else if (emotion == EmotionState.Skeptical)
            {
                targetEyeScaleY = 0.76f;
                leftEyeTilt = 6f;
                rightEyeTilt = 10f;
            }
            else if (emotion == EmotionState.Empathetic)
            {
                targetEyeScaleY = 0.94f;
                targetHappyMaskY = -0.014f;
                leftEyeTilt = 8f;
                rightEyeTilt = -8f;
            }

            float finalScaleY = Mathf.Lerp(targetEyeScaleY, 0.08f, blinkCurve);

            if (leftEyeRoot != null)
            {
                Vector3 cur = leftEyeRoot.localScale;
                leftEyeRoot.localScale = new Vector3(
                    Mathf.Lerp(cur.x, targetEyeScaleX, dt * 10f),
                    finalScaleY,
                    1f
                );
                leftEyeRoot.localRotation = Quaternion.Slerp(leftEyeRoot.localRotation, Quaternion.Euler(-4f, 15f, leftEyeTilt), dt * 9f);
            }
            if (rightEyeRoot != null)
            {
                Vector3 cur = rightEyeRoot.localScale;
                rightEyeRoot.localScale = new Vector3(
                    Mathf.Lerp(cur.x, targetEyeScaleX, dt * 10f),
                    finalScaleY,
                    1f
                );
                rightEyeRoot.localRotation = Quaternion.Slerp(rightEyeRoot.localRotation, Quaternion.Euler(-4f, -15f, rightEyeTilt), dt * 9f);
            }

            if (leftHappyMask != null)
            {
                Vector3 p = leftHappyMask.localPosition;
                leftHappyMask.localPosition = new Vector3(0f, Mathf.Lerp(p.y, targetHappyMaskY, dt * 8f), 0.0030f);
            }
            if (rightHappyMask != null)
            {
                Vector3 p = rightHappyMask.localPosition;
                rightHappyMask.localPosition = new Vector3(0f, Mathf.Lerp(p.y, targetHappyMaskY, dt * 8f), 0.0030f);
            }

            float leftHeight = 0.041f + arousal * 0.0038f;
            float rightHeight = leftHeight;
            float leftTilt = 0f;
            float rightTilt = 0f;

            switch (emotion)
            {
                case EmotionState.Curious:
                    leftHeight += 0.0030f;
                    rightHeight += 0.0014f;
                    leftTilt = -6f;
                    rightTilt = 3f;
                    break;
                case EmotionState.Joyful:
                    leftHeight += 0.0036f;
                    rightHeight += 0.0036f;
                    leftTilt = -9f;
                    rightTilt = 9f;
                    break;
                case EmotionState.Thoughtful:
                    leftHeight -= 0.0018f;
                    rightHeight -= 0.0018f;
                    leftTilt = 9f;
                    rightTilt = -9f;
                    break;
                case EmotionState.Empathetic:
                    leftHeight += 0.0024f;
                    rightHeight += 0.0024f;
                    leftTilt = -13f;
                    rightTilt = 13f;
                    break;
                case EmotionState.Surprised:
                    leftHeight += 0.0068f;
                    rightHeight += 0.0068f;
                    leftTilt = -9f;
                    rightTilt = 9f;
                    break;
                case EmotionState.Skeptical:
                    leftHeight += 0.0052f;
                    rightHeight -= 0.0028f;
                    leftTilt = -10f;
                    rightTilt = -12f;
                    break;
            }

            if (leftBrow != null)
            {
                leftBrow.localPosition = Vector3.Lerp(leftBrow.localPosition, new Vector3(0.0285f, leftHeight, 0.0295f), dt * 9f);
                leftBrow.localRotation = Quaternion.Slerp(leftBrow.localRotation, Quaternion.Euler(-6f, 15f, leftTilt), dt * 9f);
            }
            if (rightBrow != null)
            {
                rightBrow.localPosition = Vector3.Lerp(rightBrow.localPosition, new Vector3(-0.0285f, rightHeight, 0.0295f), dt * 9f);
                rightBrow.localRotation = Quaternion.Slerp(rightBrow.localRotation, Quaternion.Euler(-6f, -15f, rightTilt), dt * 9f);
            }
        }

        private void UpdateMouth()
        {
            if (mouthBars == null) return;

            float energy = StateMachine.SpeechEnergy;
            float valence = StateMachine.Valence;
            float time = Time.time;

            for (int i = 0; i < mouthBars.Length; i++)
            {
                if (mouthBars[i] == null) continue;
                float norm = (i - 3f) / 3f;
                float absNorm = Mathf.Abs(norm);
                float centerMask = 1f - absNorm * 0.52f;

                float wave = 0.5f + 0.5f * Mathf.Sin(time * 16f - i * 0.95f);
                float height = 0.0022f + energy * centerMask * (0.0075f + wave * 0.0082f);

                float smileArc = valence * 0.0076f * (norm * norm);
                float yPos = -0.024f + smileArc;
                float curveZ = 0.0342f - norm * norm * 0.0036f;

                mouthBars[i].localPosition = new Vector3(norm * 0.027f, yPos, curveZ);
                mouthBars[i].localScale = new Vector3(0.0040f, height, 0.0028f);
            }
        }

        private void UpdateMaterials()
        {
            Color accent = StateMachine.CurrentAccentColor;
            float breathe = 0.93f + 0.07f * Mathf.Sin(Time.time * 2.1f);
            float thinkPulse = StateMachine.Phase == AgentPhase.Thinking
                ? 0.78f + 0.36f * Mathf.Sin(Time.time * 6.5f)
                : 1f;
            float speakBoost = 1f + StateMachine.SpeechEnergy * 0.45f;

            ApplyEmissive(eyeHaloMaterial, accent, 2.35f * breathe * thinkPulse);
            ApplyEmissive(browMaterial, Color.Lerp(accent, Color.white, 0.20f), 1.85f * breathe);
            ApplyEmissive(mouthMaterial, Color.Lerp(accent, Color.white, 0.16f), 2.0f * speakBoost);
            ApplyEmissive(chestCoreMaterial, accent, 2.5f * breathe * thinkPulse * (0.9f + StateMachine.SpeechEnergy * 0.4f));

            if (chestCore != null)
            {
                float s = 0.036f * (0.94f + 0.08f * Mathf.Sin(Time.time * 2.1f) + StateMachine.SpeechEnergy * 0.10f);
                chestCore.localScale = new Vector3(s, s, 0.012f);
            }
            if (chestOuterRing != null)
            {
                chestOuterRing.localRotation = Quaternion.Euler(90f, Time.time * (StateMachine.Phase == AgentPhase.Thinking ? 65f : 12f), 0f);
            }
        }

        private static void ApplyEmissive(Material mat, Color color, float intensity)
        {
            if (mat == null) return;
            mat.SetColor(BaseColorId, color);
            mat.SetColor(EmissionColorId, color * intensity);
        }

        private static Material CreateMaterial(Shader shader, Color baseColor, float smoothness, float metallic, Color emission)
        {
            Material mat = new Material(shader);
            mat.SetColor(BaseColorId, baseColor);
            mat.SetFloat(SmoothnessId, smoothness);
            mat.SetFloat(MetallicId, metallic);
            if (emission.maxColorComponent > 0.001f)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor(EmissionColorId, emission);
            }
            return mat;
        }

        private GameObject CreatePrimitiveNoCollider(PrimitiveType type, string name, Transform parent, Material material)
        {
            Mesh targetMesh = null;
            if (type == PrimitiveType.Sphere) targetMesh = SphereMesh;
            else if (type == PrimitiveType.Cylinder) targetMesh = CylinderMesh;
            else if (type == PrimitiveType.Capsule) targetMesh = CapsuleMesh;

            GameObject go;
            if (targetMesh != null)
            {
                go = new GameObject(name);
                MeshFilter mf = go.AddComponent<MeshFilter>();
                mf.sharedMesh = targetMesh;
                MeshRenderer mr = go.AddComponent<MeshRenderer>();
                if (material != null) mr.sharedMaterial = material;
            }
            else
            {
                go = GameObject.CreatePrimitive(type);
                go.name = name;
                Collider col = go.GetComponent<Collider>();
                if (col != null) Destroy(col);
                Renderer r = go.GetComponent<Renderer>();
                if (r != null && material != null) r.sharedMaterial = material;
            }
            go.transform.SetParent(parent, false);
            return go;
        }
    }
}
