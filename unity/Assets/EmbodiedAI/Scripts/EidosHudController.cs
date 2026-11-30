using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Eidos
{
    public class CircumplexPlotElement : VisualElement
    {
        private Vector2 currentPoint = new Vector2(0.2f, 0.15f);
        private Color accentColor = new Color(0.20f, 0.78f, 1.0f);
        private readonly List<Vector2> trail = new List<Vector2>();

        public CircumplexPlotElement()
        {
            style.height = 114;
            style.width = Length.Percent(100);
            style.backgroundColor = new Color(0.03f, 0.045f, 0.075f, 0.92f);
            style.borderTopLeftRadius = 8;
            style.borderTopRightRadius = 8;
            style.borderBottomLeftRadius = 8;
            style.borderBottomRightRadius = 8;
            style.borderLeftWidth = 1;
            style.borderRightWidth = 1;
            style.borderTopWidth = 1;
            style.borderBottomWidth = 1;
            Color border = new Color(0.24f, 0.36f, 0.52f, 0.38f);
            style.borderLeftColor = border;
            style.borderRightColor = border;
            style.borderTopColor = border;
            style.borderBottomColor = border;
            style.marginTop = 6;
            style.marginBottom = 7;
            style.overflow = Overflow.Hidden;

            AddQuadrantLabel("ALERT", 6, 4, true, true);
            AddQuadrantLabel("JOYFUL", 6, 4, false, true);
            AddQuadrantLabel("SKEPTICAL", 6, 4, true, false);
            AddQuadrantLabel("CALM", 6, 4, false, false);

            generateVisualContent += OnGenerateVisualContent;
        }

        public void SetData(float valence, float arousal, Color accent, IReadOnlyList<Vector2> history)
        {
            currentPoint = new Vector2(valence, arousal);
            accentColor = accent;
            trail.Clear();
            if (history != null)
            {
                for (int i = 0; i < history.Count; i++)
                {
                    trail.Add(history[i]);
                }
            }
            MarkDirtyRepaint();
        }

        private void AddQuadrantLabel(string text, float xPad, float yPad, bool left, bool top)
        {
            Label lbl = new Label(text);
            lbl.style.position = Position.Absolute;
            lbl.style.fontSize = 8;
            lbl.style.letterSpacing = 1.1f;
            lbl.style.color = new Color(0.55f, 0.66f, 0.80f, 0.58f);
            if (left) lbl.style.left = xPad; else lbl.style.right = xPad;
            if (top) lbl.style.top = yPad; else lbl.style.bottom = yPad;
            Add(lbl);
        }

        private void OnGenerateVisualContent(MeshGenerationContext ctx)
        {
            float w = contentRect.width;
            float h = contentRect.height;
            if (w < 20f || h < 20f) return;

            Painter2D p = ctx.painter2D;
            Vector2 center = new Vector2(w * 0.5f, h * 0.5f);
            float radius = Mathf.Min(w, h) * 0.41f;

            p.lineWidth = 1f;
            p.strokeColor = new Color(0.32f, 0.46f, 0.64f, 0.24f);
            p.BeginPath();
            p.Arc(center, radius, Angle.Degrees(0), Angle.Degrees(360));
            p.Stroke();

            p.BeginPath();
            p.Arc(center, radius * 0.5f, Angle.Degrees(0), Angle.Degrees(360));
            p.Stroke();

            p.strokeColor = new Color(0.36f, 0.52f, 0.72f, 0.30f);
            p.BeginPath();
            p.MoveTo(new Vector2(center.x - radius - 8f, center.y));
            p.LineTo(new Vector2(center.x + radius + 8f, center.y));
            p.MoveTo(new Vector2(center.x, center.y - radius - 8f));
            p.LineTo(new Vector2(center.x, center.y + radius + 8f));
            p.Stroke();

            if (trail.Count > 1)
            {
                for (int i = 1; i < trail.Count; i++)
                {
                    float alpha = (i / (float)trail.Count) * 0.65f;
                    p.strokeColor = new Color(accentColor.r, accentColor.g, accentColor.b, alpha);
                    p.lineWidth = 1.6f;
                    Vector2 a = MapToCanvas(trail[i - 1], center, radius);
                    Vector2 b = MapToCanvas(trail[i], center, radius);
                    p.BeginPath();
                    p.MoveTo(a);
                    p.LineTo(b);
                    p.Stroke();
                }
            }

            Vector2 live = MapToCanvas(currentPoint, center, radius);
            p.fillColor = new Color(accentColor.r, accentColor.g, accentColor.b, 0.26f);
            p.BeginPath();
            p.Arc(live, 9.0f, Angle.Degrees(0), Angle.Degrees(360));
            p.Fill();

            p.fillColor = accentColor;
            p.BeginPath();
            p.Arc(live, 4.2f, Angle.Degrees(0), Angle.Degrees(360));
            p.Fill();

            p.fillColor = Color.white;
            p.BeginPath();
            p.Arc(live, 1.9f, Angle.Degrees(0), Angle.Degrees(360));
            p.Fill();
        }

        private static Vector2 MapToCanvas(Vector2 va, Vector2 center, float radius)
        {
            return new Vector2(
                center.x + Mathf.Clamp(va.x, -1f, 1f) * radius,
                center.y - Mathf.Clamp(va.y, -1f, 1f) * radius
            );
        }
    }

    public class EidosHudController : MonoBehaviour
    {
        public UIDocument Document;
        public Font UiFont;
        public WebDomBridge DomBridge;

        public event Action<string> OnSubmitMessage;
        public event Action OnUserTyping;
        public event Action OnResetConversation;
        public event Action OnResetCamera;
        public event Action<bool> OnVoiceToggled;
        public event Action<TransportMode> OnTransportModeChanged;
        public event Action<string> OnBackendUrlChanged;
        public event Action<string> OnPingBackendRequested;
        public event Action<string, string, string> OnByokConfigChanged;
        public event Action<bool, EmotionState, GestureType> OnStimulusLockChanged;

        public bool IsPointerOverUi => hoveredPanels > 0;

        private int hoveredPanels = 0;
        private bool telemetryExpanded = true;
        private bool byokPopoverOpen = false;
        private TransportMode currentTransportMode = TransportMode.LocalDemo;
        private bool voiceEnabled = true;
        private GestureType selectedStimulus = GestureType.None;
        private Button autoStimBtn;
        private readonly Dictionary<GestureType, Button> stimulusButtons = new Dictionary<GestureType, Button>();
        private readonly Dictionary<GestureType, EmotionState> stimulusEmotions = new Dictionary<GestureType, EmotionState>();

        private Label modeBadgeLabel;
        private VisualElement modeBadgePill;
        private Label phasePillLabel;
        private VisualElement phaseDot;
        private Button voiceToggleBtn;

        private VisualElement telemetryBody;
        private Button telemetryToggleBtn;
        private CircumplexPlotElement circumplexPlot;
        private Label emotionValueLabel;
        private Label gestureValueLabel;
        private Label latencyValueLabel;
        private Label providerValueLabel;
        private VisualElement valenceFill;
        private VisualElement arousalFill;
        private VisualElement speechFill;
        private Label valenceNumLabel;
        private Label arousalNumLabel;
        private Label speechNumLabel;

        private Button localModeBtn;
        private Button backendModeBtn;
        private Button byokModeBtn;
        private VisualElement pythonConfigBox;
        private VisualElement byokSummaryBox;
        private Label byokSummaryLabel;
        private VisualElement byokPopover;
        private TextField backendUrlField;
        private TextField byokEndpointField;
        private TextField byokModelField;
        private TextField byokKeyField;
        private Label backendStatusLabel;

        private ScrollView transcriptScroll;
        private TextField inputField;
        private Button sendBtn;
        private Label activeStreamingLabel;
        private Label activeSpeakerLabel;
        private Label activeMetaLabel;
        private bool activeBubbleSimulated = true;
        private int activeBubbleLatencyMs = 0;

        private readonly Color panelBg = new Color(0.043f, 0.062f, 0.098f, 0.86f);
        private readonly Color popoverBg = new Color(0.048f, 0.070f, 0.114f, 0.96f);
        private readonly Color cardBg = new Color(0.072f, 0.102f, 0.156f, 0.82f);
        private readonly Color borderColor = new Color(0.32f, 0.46f, 0.66f, 0.34f);
        private readonly Color textPrimary = new Color(0.92f, 0.95f, 0.99f, 1f);
        private readonly Color textMuted = new Color(0.56f, 0.67f, 0.81f, 1f);
        private readonly Color ethBlue = new Color(0.18f, 0.68f, 0.98f, 1f);

        private void OnEnable()
        {
            if (Document == null) Document = GetComponent<UIDocument>();
            if (Document == null) return;
            BuildInterface();
        }

        private void BuildInterface()
        {
            VisualElement root = Document.rootVisualElement;
            root.Clear();
            root.pickingMode = PickingMode.Ignore;
            root.style.flexGrow = 1;
            root.style.width = Length.Percent(100);
            root.style.height = Length.Percent(100);
            root.style.color = textPrimary;
            if (UiFont != null)
            {
                root.style.unityFontDefinition = FontDefinition.FromFont(UiFont);
            }

            BuildTopHeader(root);
            BuildTelemetryDrawer(root);
            BuildByokPopover(root);
            BuildDialogueDock(root);
            SetModeBadge(true, "local_rule_engine");
        }

        private void BuildTopHeader(VisualElement root)
        {
            VisualElement header = CreateGlassPanel();
            header.style.position = Position.Absolute;
            header.style.left = 18;
            header.style.top = 14;
            header.style.flexDirection = FlexDirection.Row;
            header.style.alignItems = Align.Center;
            header.style.paddingLeft = 14;
            header.style.paddingRight = 12;
            header.style.paddingTop = 8;
            header.style.paddingBottom = 8;
            RegisterHoverGuard(header);

            VisualElement titleCol = new VisualElement();
            titleCol.style.marginRight = 12;

            Label title = new Label("EIDOS-01");
            title.style.fontSize = 15;
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.letterSpacing = 1.6f;
            title.style.color = textPrimary;
            titleCol.Add(title);

            Label subtitle = new Label("EMBODIED AFFECTIVE DIALOGUE PROTOTYPE");
            subtitle.style.fontSize = 9;
            subtitle.style.letterSpacing = 1.1f;
            subtitle.style.color = textMuted;
            titleCol.Add(subtitle);
            header.Add(titleCol);

            modeBadgePill = new VisualElement();
            modeBadgePill.style.paddingLeft = 9;
            modeBadgePill.style.paddingRight = 9;
            modeBadgePill.style.paddingTop = 4;
            modeBadgePill.style.paddingBottom = 4;
            modeBadgePill.style.borderTopLeftRadius = 12;
            modeBadgePill.style.borderTopRightRadius = 12;
            modeBadgePill.style.borderBottomLeftRadius = 12;
            modeBadgePill.style.borderBottomRightRadius = 12;
            modeBadgePill.style.marginRight = 8;

            modeBadgeLabel = new Label("SIMULATED LOCAL");
            modeBadgeLabel.style.fontSize = 10;
            modeBadgeLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            modeBadgeLabel.style.letterSpacing = 0.8f;
            modeBadgePill.Add(modeBadgeLabel);
            header.Add(modeBadgePill);

            VisualElement phasePill = new VisualElement();
            phasePill.style.flexDirection = FlexDirection.Row;
            phasePill.style.alignItems = Align.Center;
            phasePill.style.backgroundColor = cardBg;
            phasePill.style.paddingLeft = 9;
            phasePill.style.paddingRight = 9;
            phasePill.style.paddingTop = 4;
            phasePill.style.paddingBottom = 4;
            phasePill.style.borderTopLeftRadius = 12;
            phasePill.style.borderTopRightRadius = 12;
            phasePill.style.borderBottomLeftRadius = 12;
            phasePill.style.borderBottomRightRadius = 12;
            phasePill.style.marginRight = 8;

            phaseDot = new VisualElement();
            phaseDot.style.width = 7;
            phaseDot.style.height = 7;
            phaseDot.style.borderTopLeftRadius = 4;
            phaseDot.style.borderTopRightRadius = 4;
            phaseDot.style.borderBottomLeftRadius = 4;
            phaseDot.style.borderBottomRightRadius = 4;
            phaseDot.style.backgroundColor = ethBlue;
            phaseDot.style.marginRight = 6;
            phasePill.Add(phaseDot);

            phasePillLabel = new Label("IDLE");
            phasePillLabel.style.fontSize = 10;
            phasePillLabel.style.letterSpacing = 0.8f;
            phasePillLabel.style.color = textPrimary;
            phasePill.Add(phasePillLabel);
            header.Add(phasePill);

            voiceToggleBtn = CreateChipButton("Voice: ON", ToggleVoice);
            voiceToggleBtn.style.marginBottom = 0;
            voiceToggleBtn.style.marginRight = 6;
            header.Add(voiceToggleBtn);

            Button resetCamBtn = CreateChipButton("Reset View", () => OnResetCamera?.Invoke());
            resetCamBtn.style.marginBottom = 0;
            resetCamBtn.style.marginRight = 0;
            header.Add(resetCamBtn);

            root.Add(header);
        }

        private void BuildTelemetryDrawer(VisualElement root)
        {
            VisualElement panel = CreateGlassPanel();
            panel.style.position = Position.Absolute;
            panel.style.right = 18;
            panel.style.top = 14;
            panel.style.width = 294;
            panel.style.paddingLeft = 12;
            panel.style.paddingRight = 12;
            panel.style.paddingTop = 9;
            panel.style.paddingBottom = 11;
            RegisterHoverGuard(panel);

            VisualElement topRow = new VisualElement();
            topRow.style.flexDirection = FlexDirection.Row;
            topRow.style.justifyContent = Justify.SpaceBetween;
            topRow.style.alignItems = Align.Center;

            Label heading = new Label("AFFECTIVE TELEMETRY");
            heading.style.fontSize = 10;
            heading.style.unityFontStyleAndWeight = FontStyle.Bold;
            heading.style.letterSpacing = 1.3f;
            heading.style.color = ethBlue;
            topRow.Add(heading);

            telemetryToggleBtn = CreateChipButton("Hide", ToggleTelemetry);
            telemetryToggleBtn.style.marginBottom = 0;
            telemetryToggleBtn.style.marginRight = 0;
            topRow.Add(telemetryToggleBtn);
            panel.Add(topRow);

            telemetryBody = new VisualElement();
            telemetryBody.style.marginTop = 3;

            circumplexPlot = new CircumplexPlotElement();
            telemetryBody.Add(circumplexPlot);

            emotionValueLabel = AddKeyValueRow(telemetryBody, "Emotion", "Curious");
            gestureValueLabel = AddKeyValueRow(telemetryBody, "Gesture", "Idle Posture");
            latencyValueLabel = AddKeyValueRow(telemetryBody, "Turn Latency", "0 ms");
            providerValueLabel = AddKeyValueRow(telemetryBody, "Engine", "local_rule_engine");

            valenceFill = AddMeterBar(telemetryBody, "Valence", out valenceNumLabel);
            arousalFill = AddMeterBar(telemetryBody, "Arousal", out arousalNumLabel);
            speechFill = AddMeterBar(telemetryBody, "Vocal Env", out speechNumLabel);

            Label stimHeader = new Label("BEHAVIOR STIMULUS");
            stimHeader.style.fontSize = 9;
            stimHeader.style.letterSpacing = 1.1f;
            stimHeader.style.color = textMuted;
            stimHeader.style.marginTop = 7;
            stimHeader.style.marginBottom = 4;
            telemetryBody.Add(stimHeader);

            VisualElement stimWrap = new VisualElement();
            stimWrap.style.flexDirection = FlexDirection.Row;
            stimWrap.style.flexWrap = Wrap.Wrap;
            stimulusButtons.Clear();
            stimulusEmotions.Clear();
            autoStimBtn = CreateChipButton("Auto", () => SelectStimulus(GestureType.None, EmotionState.Curious));
            stimWrap.Add(autoStimBtn);
            AddStimulusChip(stimWrap, "Greet", EmotionState.Joyful, GestureType.Greet);
            AddStimulusChip(stimWrap, "Explain", EmotionState.Curious, GestureType.Explain);
            AddStimulusChip(stimWrap, "Ponder", EmotionState.Thoughtful, GestureType.Ponder);
            AddStimulusChip(stimWrap, "Empathy", EmotionState.Empathetic, GestureType.Empathy);
            AddStimulusChip(stimWrap, "Surprise", EmotionState.Surprised, GestureType.Surprise);
            AddStimulusChip(stimWrap, "Skeptical", EmotionState.Skeptical, GestureType.Skeptical);
            telemetryBody.Add(stimWrap);
            RefreshStimulusStyles();

            Label connHeader = new Label("INFERENCE TRANSPORT");
            connHeader.style.fontSize = 9;
            connHeader.style.letterSpacing = 1.1f;
            connHeader.style.color = textMuted;
            connHeader.style.marginTop = 6;
            connHeader.style.marginBottom = 4;
            telemetryBody.Add(connHeader);

            VisualElement modeRow = new VisualElement();
            modeRow.style.flexDirection = FlexDirection.Row;
            modeRow.style.marginBottom = 6;

            localModeBtn = CreateChipButton("Local", () => SelectTransportMode(TransportMode.LocalDemo));
            localModeBtn.style.flexGrow = 1;
            localModeBtn.style.marginBottom = 0;

            backendModeBtn = CreateChipButton("Python API", () => SelectTransportMode(TransportMode.PythonBackend));
            backendModeBtn.style.flexGrow = 1;
            backendModeBtn.style.marginBottom = 0;

            byokModeBtn = CreateChipButton("BYOK LLM", () => SelectTransportMode(TransportMode.DirectByokLlm));
            byokModeBtn.style.flexGrow = 1;
            byokModeBtn.style.marginRight = 0;
            byokModeBtn.style.marginBottom = 0;

            modeRow.Add(localModeBtn);
            modeRow.Add(backendModeBtn);
            modeRow.Add(byokModeBtn);
            telemetryBody.Add(modeRow);

            pythonConfigBox = new VisualElement();
            VisualElement urlRow = new VisualElement();
            urlRow.style.flexDirection = FlexDirection.Row;
            urlRow.style.alignItems = Align.Center;

            backendUrlField = new TextField();
            backendUrlField.value = "http://localhost:8000";
            backendUrlField.style.flexGrow = 1;
            backendUrlField.style.flexShrink = 1;
            backendUrlField.style.minWidth = 0;
            backendUrlField.style.height = 28;
            backendUrlField.style.marginRight = 6;
            backendUrlField.style.fontSize = 11f;
            StyleTextField(backendUrlField);
            backendUrlField.RegisterValueChangedCallback(evt => OnBackendUrlChanged?.Invoke(evt.newValue));
            RegisterDomFieldProxy(backendUrlField, "backend_url", "http://localhost:8000", false);
            urlRow.Add(backendUrlField);

            Button pingBtn = CreateChipButton("Ping", () => OnPingBackendRequested?.Invoke(backendUrlField.value));
            pingBtn.style.height = 28;
            pingBtn.style.marginBottom = 0;
            pingBtn.style.marginRight = 0;
            urlRow.Add(pingBtn);
            pythonConfigBox.Add(urlRow);
            telemetryBody.Add(pythonConfigBox);

            byokSummaryBox = new VisualElement();
            byokSummaryBox.style.flexDirection = FlexDirection.Row;
            byokSummaryBox.style.justifyContent = Justify.SpaceBetween;
            byokSummaryBox.style.alignItems = Align.Center;
            byokSummaryBox.style.backgroundColor = cardBg;
            byokSummaryBox.style.borderTopLeftRadius = 7;
            byokSummaryBox.style.borderTopRightRadius = 7;
            byokSummaryBox.style.borderBottomLeftRadius = 7;
            byokSummaryBox.style.borderBottomRightRadius = 7;
            byokSummaryBox.style.paddingLeft = 9;
            byokSummaryBox.style.paddingRight = 6;
            byokSummaryBox.style.paddingTop = 5;
            byokSummaryBox.style.paddingBottom = 5;

            byokSummaryLabel = new Label("gpt-4o-mini • No key");
            byokSummaryLabel.style.fontSize = 10;
            byokSummaryLabel.style.color = textPrimary;
            byokSummaryLabel.style.flexShrink = 1;
            byokSummaryLabel.style.overflow = Overflow.Hidden;
            byokSummaryBox.Add(byokSummaryLabel);

            Button cfgBtn = CreateChipButton("Configure", () => SetByokPopoverOpen(!byokPopoverOpen));
            cfgBtn.style.marginBottom = 0;
            cfgBtn.style.marginRight = 0;
            cfgBtn.style.backgroundColor = new Color(0.42f, 0.32f, 0.72f, 0.92f);
            byokSummaryBox.Add(cfgBtn);
            telemetryBody.Add(byokSummaryBox);

            backendStatusLabel = new Label("Static client-side demo active (zero keys bundled).");
            backendStatusLabel.style.fontSize = 9.5f;
            backendStatusLabel.style.color = textMuted;
            backendStatusLabel.style.marginTop = 6;
            backendStatusLabel.style.whiteSpace = WhiteSpace.Normal;
            telemetryBody.Add(backendStatusLabel);

            panel.Add(telemetryBody);
            root.Add(panel);
            RefreshTransportPanels();
        }

        private void BuildByokPopover(VisualElement root)
        {
            byokPopover = CreateGlassPanel();
            byokPopover.style.position = Position.Absolute;
            byokPopover.style.right = 324;
            byokPopover.style.bottom = 18;
            byokPopover.style.width = 344;
            byokPopover.style.backgroundColor = popoverBg;
            byokPopover.style.borderLeftColor = new Color(0.48f, 0.38f, 0.86f, 0.55f);
            byokPopover.style.borderRightColor = new Color(0.48f, 0.38f, 0.86f, 0.55f);
            byokPopover.style.borderTopColor = new Color(0.48f, 0.38f, 0.86f, 0.55f);
            byokPopover.style.borderBottomColor = new Color(0.48f, 0.38f, 0.86f, 0.55f);
            byokPopover.style.paddingLeft = 14;
            byokPopover.style.paddingRight = 14;
            byokPopover.style.paddingTop = 12;
            byokPopover.style.paddingBottom = 13;
            byokPopover.style.display = DisplayStyle.None;
            RegisterHoverGuard(byokPopover);

            VisualElement topRow = new VisualElement();
            topRow.style.flexDirection = FlexDirection.Row;
            topRow.style.justifyContent = Justify.SpaceBetween;
            topRow.style.alignItems = Align.Center;
            topRow.style.marginBottom = 8;

            Label heading = new Label("BYOK LLM CONFIGURATION");
            heading.style.fontSize = 10.5f;
            heading.style.unityFontStyleAndWeight = FontStyle.Bold;
            heading.style.letterSpacing = 1.2f;
            heading.style.color = new Color(0.72f, 0.64f, 1.0f);
            topRow.Add(heading);

            Button closeBtn = CreateChipButton("Done", () => SetByokPopoverOpen(false));
            closeBtn.style.marginBottom = 0;
            closeBtn.style.marginRight = 0;
            closeBtn.style.backgroundColor = new Color(0.14f, 0.46f, 0.76f, 0.92f);
            topRow.Add(closeBtn);
            byokPopover.Add(topRow);

            Label presetLbl = new Label("PROVIDER PRESETS");
            presetLbl.style.fontSize = 9;
            presetLbl.style.letterSpacing = 1.0f;
            presetLbl.style.color = textMuted;
            presetLbl.style.marginBottom = 4;
            byokPopover.Add(presetLbl);

            VisualElement presetRow = new VisualElement();
            presetRow.style.flexDirection = FlexDirection.Row;
            presetRow.style.flexWrap = Wrap.Wrap;
            presetRow.style.marginBottom = 6;
            presetRow.Add(CreateChipButton("OpenAI", () => ApplyByokPreset("https://api.openai.com/v1/chat/completions", "gpt-4o-mini")));
            presetRow.Add(CreateChipButton("OpenRouter", () => ApplyByokPreset("https://openrouter.ai/api/v1/chat/completions", "openai/gpt-4o-mini")));
            presetRow.Add(CreateChipButton("Groq", () => ApplyByokPreset("https://api.groq.com/openai/v1/chat/completions", "llama-3.1-8b-instant")));
            presetRow.Add(CreateChipButton("Ollama (Local)", () => ApplyByokPreset("http://localhost:11434/v1/chat/completions", "llama3.2")));
            byokPopover.Add(presetRow);

            byokEndpointField = AddStackedInput(byokPopover, "Endpoint URL (OpenAI-compatible)", "https://api.openai.com/v1/chat/completions", false);
            byokModelField = AddStackedInput(byokPopover, "Model", "gpt-4o-mini", false);

            Label keyLbl = new Label("API Key (optional for local Ollama)");
            keyLbl.style.fontSize = 10;
            keyLbl.style.color = textMuted;
            keyLbl.style.marginTop = 8;
            keyLbl.style.marginBottom = 4;
            byokPopover.Add(keyLbl);

            VisualElement keyRow = new VisualElement();
            keyRow.style.flexDirection = FlexDirection.Row;
            keyRow.style.alignItems = Align.Center;

            byokKeyField = new TextField();
            byokKeyField.value = string.Empty;
            byokKeyField.isPasswordField = true;
            byokKeyField.style.flexGrow = 1;
            byokKeyField.style.flexShrink = 1;
            byokKeyField.style.minWidth = 0;
            byokKeyField.style.height = 30;
            byokKeyField.style.marginRight = 6;
            byokKeyField.style.fontSize = 11.5f;
            StyleTextField(byokKeyField);
            byokKeyField.RegisterValueChangedCallback(_ => EmitByokConfig());
            keyRow.Add(byokKeyField);

            Button clearKeyBtn = CreateChipButton("Clear", () =>
            {
                byokKeyField.value = string.Empty;
                EmitByokConfig();
            });
            clearKeyBtn.style.height = 30;
            clearKeyBtn.style.marginBottom = 0;
            clearKeyBtn.style.marginRight = 0;
            keyRow.Add(clearKeyBtn);
            byokPopover.Add(keyRow);

            byokEndpointField.RegisterValueChangedCallback(_ => EmitByokConfig());
            byokModelField.RegisterValueChangedCallback(_ => EmitByokConfig());

            Label privacyNote = new Label("Key lives strictly in browser tab memory (never stored or bundled). For production use, switch to Python API so credentials stay server-side.");
            privacyNote.style.fontSize = 9.5f;
            privacyNote.style.color = textMuted;
            privacyNote.style.marginTop = 9;
            privacyNote.style.whiteSpace = WhiteSpace.Normal;
            byokPopover.Add(privacyNote);

            root.Add(byokPopover);
        }

        private TextField AddStackedInput(VisualElement parent, string labelText, string defaultValue, bool isPassword)
        {
            Label lbl = new Label(labelText);
            lbl.style.fontSize = 10;
            lbl.style.color = textMuted;
            lbl.style.marginTop = 7;
            lbl.style.marginBottom = 4;
            parent.Add(lbl);

            TextField field = new TextField();
            field.value = defaultValue;
            field.isPasswordField = isPassword;
            field.style.width = Length.Percent(100);
            field.style.height = 30;
            field.style.fontSize = 11.5f;
            StyleTextField(field);
            parent.Add(field);
            return field;
        }

        private void ApplyByokPreset(string endpoint, string model)
        {
            if (byokEndpointField != null) byokEndpointField.value = endpoint;
            if (byokModelField != null) byokModelField.value = model;
            EmitByokConfig();
        }

        private void SetByokPopoverOpen(bool open)
        {
            if (DomBridge != null && DomBridge.IsWebRuntime)
            {
                byokPopoverOpen = open;
                if (open)
                {
                    DomBridge.OpenByokModal(
                        byokEndpointField != null ? byokEndpointField.value : "https://api.openai.com/v1/chat/completions",
                        byokModelField != null ? byokModelField.value : "gpt-4o-mini",
                        byokKeyField != null ? byokKeyField.value : string.Empty
                    );
                }
                else
                {
                    DomBridge.CloseByokModal();
                }
                return;
            }
            byokPopoverOpen = open;
            if (byokPopover != null)
            {
                byokPopover.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
            }
        }

        public void ApplyExternalByokConfig(string endpoint, string model, string apiKey)
        {
            byokPopoverOpen = false;
            if (byokEndpointField != null) byokEndpointField.SetValueWithoutNotify(endpoint ?? string.Empty);
            if (byokModelField != null) byokModelField.SetValueWithoutNotify(model ?? string.Empty);
            if (byokKeyField != null) byokKeyField.SetValueWithoutNotify(apiKey ?? string.Empty);
            RefreshByokSummary(model, apiKey);
        }

        public void ApplyExternalFieldValue(string fieldId, string value)
        {
            if (fieldId == "chat" && inputField != null)
            {
                inputField.SetValueWithoutNotify(value ?? string.Empty);
                if (!string.IsNullOrEmpty(value)) OnUserTyping?.Invoke();
            }
            else if (fieldId == "backend_url" && backendUrlField != null)
            {
                backendUrlField.SetValueWithoutNotify(value ?? string.Empty);
                OnBackendUrlChanged?.Invoke(value ?? string.Empty);
            }
        }

        public void SubmitExternalChat(string value)
        {
            if (inputField != null) inputField.SetValueWithoutNotify(string.Empty);
            string trimmed = (value ?? string.Empty).Trim();
            if (!string.IsNullOrEmpty(trimmed))
            {
                OnSubmitMessage?.Invoke(trimmed);
            }
        }

        private void RegisterDomFieldProxy(TextField field, string fieldId, string placeholder, bool submitOnEnter)
        {
            field.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (DomBridge == null || !DomBridge.IsWebRuntime) return;
                Rect wb = field.worldBound;
                VisualElement root = Document != null ? Document.rootVisualElement : null;
                if (root == null || root.layout.width < 10f || root.layout.height < 10f) return;
                Rect norm = new Rect(
                    wb.x / root.layout.width,
                    wb.y / root.layout.height,
                    wb.width / root.layout.width,
                    wb.height / root.layout.height
                );
                field.Blur();
                DomBridge.OpenDomField(fieldId, field.value ?? string.Empty, placeholder, norm, submitOnEnter);
                evt.StopPropagation();
            }, TrickleDown.TrickleDown);
        }

        private void EmitByokConfig()
        {
            string ep = byokEndpointField != null ? byokEndpointField.value : string.Empty;
            string model = byokModelField != null ? byokModelField.value : string.Empty;
            string key = byokKeyField != null ? byokKeyField.value : string.Empty;
            RefreshByokSummary(model, key);
            OnByokConfigChanged?.Invoke(ep, model, key);
        }

        private void RefreshByokSummary(string model, string key)
        {
            if (byokSummaryLabel == null) return;
            string cleanModel = string.IsNullOrWhiteSpace(model) ? "model" : model.Trim();
            if (cleanModel.Length > 18) cleanModel = cleanModel.Substring(0, 18);
            string keyState = string.IsNullOrWhiteSpace(key) ? "No key" : "Key in RAM";
            byokSummaryLabel.text = cleanModel + " • " + keyState;
        }

        private void BuildDialogueDock(VisualElement root)
        {
            VisualElement dock = CreateGlassPanel();
            dock.style.position = Position.Absolute;
            dock.style.left = 18;
            dock.style.bottom = 16;
            dock.style.width = 430;
            dock.style.paddingLeft = 14;
            dock.style.paddingRight = 14;
            dock.style.paddingTop = 10;
            dock.style.paddingBottom = 12;
            RegisterHoverGuard(dock);

            VisualElement dockHeader = new VisualElement();
            dockHeader.style.flexDirection = FlexDirection.Row;
            dockHeader.style.justifyContent = Justify.SpaceBetween;
            dockHeader.style.alignItems = Align.Center;
            dockHeader.style.marginBottom = 6;

            Label logLabel = new Label("CONVERSATIONAL STREAM");
            logLabel.style.fontSize = 10;
            logLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            logLabel.style.letterSpacing = 1.2f;
            logLabel.style.color = ethBlue;
            dockHeader.Add(logLabel);

            Button resetBtn = CreateChipButton("Reset", () => OnResetConversation?.Invoke());
            resetBtn.style.marginBottom = 0;
            resetBtn.style.marginRight = 0;
            dockHeader.Add(resetBtn);
            dock.Add(dockHeader);

            transcriptScroll = new ScrollView(ScrollViewMode.Vertical);
            transcriptScroll.style.height = 132;
            transcriptScroll.style.backgroundColor = new Color(0.025f, 0.036f, 0.060f, 0.72f);
            transcriptScroll.style.borderTopLeftRadius = 8;
            transcriptScroll.style.borderTopRightRadius = 8;
            transcriptScroll.style.borderBottomLeftRadius = 8;
            transcriptScroll.style.borderBottomRightRadius = 8;
            transcriptScroll.style.paddingLeft = 9;
            transcriptScroll.style.paddingRight = 9;
            transcriptScroll.style.paddingTop = 7;
            transcriptScroll.style.paddingBottom = 7;
            transcriptScroll.style.marginBottom = 8;
            dock.Add(transcriptScroll);

            VisualElement promptWrap = new VisualElement();
            promptWrap.style.flexDirection = FlexDirection.Row;
            promptWrap.style.flexWrap = Wrap.Wrap;
            promptWrap.style.marginBottom = 6;

            AddQuickPrompt(promptWrap, "Introduce yourself", "Hello, please introduce yourself.");
            AddQuickPrompt(promptWrap, "Static hosting", "How are you hosted on github.io, and why can't API keys leak here?");
            AddQuickPrompt(promptWrap, "Spacetime", "Explain spacetime curvature like Digital Einstein.");
            AddQuickPrompt(promptWrap, "Affect model", "How do you model emotion and valence-arousal?");
            AddQuickPrompt(promptWrap, "Real LLM?", "Wait, are you actually powered by an LLM?");
            AddQuickPrompt(promptWrap, "Overwhelmed", "I'm feeling a bit overwhelmed with deadlines today.");
            AddQuickPrompt(promptWrap, "Surprise me", "Tell me something surprising about digital humans!");
            dock.Add(promptWrap);

            VisualElement inputRow = new VisualElement();
            inputRow.style.flexDirection = FlexDirection.Row;
            inputRow.style.alignItems = Align.Center;

            inputField = new TextField();
            inputField.value = string.Empty;
            inputField.style.flexGrow = 1;
            inputField.style.marginRight = 8;
            inputField.style.height = 34;
            inputField.style.fontSize = 12;
            StyleTextField(inputField);
            RegisterDomFieldProxy(inputField, "chat", "Ask EIDOS-01 anything...", true);
            inputField.RegisterValueChangedCallback(evt =>
            {
                if (!string.IsNullOrEmpty(evt.newValue)) OnUserTyping?.Invoke();
            });
            inputField.RegisterCallback<KeyDownEvent>(evt =>
            {
                if (evt.keyCode == KeyCode.Return || evt.keyCode == KeyCode.KeypadEnter)
                {
                    SubmitCurrentInput();
                    evt.StopPropagation();
                }
            });
            inputRow.Add(inputField);

            sendBtn = new Button(SubmitCurrentInput);
            sendBtn.text = "Send";
            sendBtn.style.height = 34;
            sendBtn.style.paddingLeft = 16;
            sendBtn.style.paddingRight = 16;
            sendBtn.style.borderTopLeftRadius = 7;
            sendBtn.style.borderTopRightRadius = 7;
            sendBtn.style.borderBottomLeftRadius = 7;
            sendBtn.style.borderBottomRightRadius = 7;
            sendBtn.style.backgroundColor = new Color(0.14f, 0.56f, 0.88f, 0.95f);
            sendBtn.style.color = Color.white;
            sendBtn.style.unityFontStyleAndWeight = FontStyle.Bold;
            sendBtn.style.fontSize = 12;
            sendBtn.style.borderLeftWidth = 0;
            sendBtn.style.borderRightWidth = 0;
            sendBtn.style.borderTopWidth = 0;
            sendBtn.style.borderBottomWidth = 0;
            inputRow.Add(sendBtn);

            dock.Add(inputRow);
            root.Add(dock);
        }

        private void AddQuickPrompt(VisualElement parent, string shortTitle, string fullMessage)
        {
            Button chip = CreateChipButton(shortTitle, () => OnSubmitMessage?.Invoke(fullMessage));
            parent.Add(chip);
        }

        private void SubmitCurrentInput()
        {
            if (inputField == null) return;
            string text = (inputField.value ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(text)) return;
            inputField.value = string.Empty;
            OnSubmitMessage?.Invoke(text);
        }

        public void SetInputEnabled(bool enabled)
        {
            if (sendBtn != null) sendBtn.SetEnabled(enabled);
        }

        public void AppendUserMessage(string text)
        {
            AddTranscriptBubble("YOU", text, new Color(0.76f, 0.84f, 0.94f), new Color(0.11f, 0.16f, 0.24f, 0.9f), null);
        }

        public Label BeginAgentMessage(EmotionState emotion, bool simulated, int latencyMs)
        {
            activeBubbleSimulated = simulated;
            activeBubbleLatencyMs = latencyMs;
            string meta = (simulated ? "SIM" : "LLM") + " • " + emotion.ToString().ToUpperInvariant() + " • " + latencyMs + "ms";
            Color accent = AffectiveCatalog.GetAccentColor(emotion);
            activeStreamingLabel = AddTranscriptBubble("EIDOS-01", string.Empty, accent, new Color(0.06f, 0.10f, 0.17f, 0.92f), meta, out activeSpeakerLabel, out activeMetaLabel);
            return activeStreamingLabel;
        }

        public void UpdateActiveAgentEmotion(EmotionState emotion)
        {
            if (activeSpeakerLabel != null)
            {
                activeSpeakerLabel.style.color = AffectiveCatalog.GetAccentColor(emotion);
            }
            if (activeMetaLabel != null)
            {
                activeMetaLabel.text = (activeBubbleSimulated ? "SIM" : "LLM") + " • " + emotion.ToString().ToUpperInvariant() + " • " + activeBubbleLatencyMs + "ms";
            }
        }

        public void UpdateStreamingText(string partialText)
        {
            if (activeStreamingLabel == null) return;
            activeStreamingLabel.text = partialText;
            ScrollToBottom();
        }

        public void ClearTranscript()
        {
            if (transcriptScroll != null) transcriptScroll.Clear();
            activeStreamingLabel = null;
            activeSpeakerLabel = null;
            activeMetaLabel = null;
        }

        public void SetBackendStatus(string message, bool isError)
        {
            if (backendStatusLabel == null) return;
            backendStatusLabel.text = message;
            backendStatusLabel.style.color = isError
                ? new Color(1.0f, 0.54f, 0.48f)
                : new Color(0.45f, 0.90f, 0.72f);
        }

        public void SetModeBadge(bool simulated, string provider)
        {
            if (modeBadgeLabel == null || modeBadgePill == null) return;

            if (simulated)
            {
                modeBadgeLabel.text = provider == "python_rule_fallback" ? "PYTHON SIMULATED" : "SIMULATED LOCAL";
                modeBadgeLabel.style.color = new Color(1.0f, 0.84f, 0.45f);
                modeBadgePill.style.backgroundColor = new Color(0.32f, 0.22f, 0.06f, 0.88f);
            }
            else
            {
                string prefix = !string.IsNullOrEmpty(provider) && provider.StartsWith("byok:") ? "LIVE BYOK: " : "LIVE: ";
                string rawName = !string.IsNullOrEmpty(provider) ? provider.Replace("byok:", string.Empty).Replace("llm:", string.Empty) : "LLM";
                string shortProv = rawName.ToUpperInvariant();
                if (shortProv.Length > 16) shortProv = shortProv.Substring(0, 16);
                modeBadgeLabel.text = prefix + shortProv;
                modeBadgeLabel.style.color = new Color(0.40f, 0.96f, 0.76f);
                modeBadgePill.style.backgroundColor = new Color(0.06f, 0.28f, 0.22f, 0.90f);
            }

            if (providerValueLabel != null)
            {
                providerValueLabel.text = string.IsNullOrEmpty(provider) ? "local_rule_engine" : provider;
            }
        }

        public void UpdateTelemetry(AffectiveStateMachine state, int lastLatencyMs)
        {
            if (state == null || circumplexPlot == null) return;

            Color accent = state.CurrentAccentColor;
            circumplexPlot.SetData(state.Valence, state.Arousal, accent, state.Trajectory);

            if (phasePillLabel != null) phasePillLabel.text = state.Phase.ToString().ToUpperInvariant();
            if (phaseDot != null) phaseDot.style.backgroundColor = accent;

            if (emotionValueLabel != null)
            {
                emotionValueLabel.text = state.CurrentEmotion.ToString();
                emotionValueLabel.style.color = accent;
            }
            if (gestureValueLabel != null)
            {
                gestureValueLabel.text = AffectiveCatalog.ToDisplayGesture(state.ActiveGesture);
            }
            if (latencyValueLabel != null)
            {
                latencyValueLabel.text = lastLatencyMs + " ms";
            }

            UpdateSignedBar(valenceFill, valenceNumLabel, state.Valence, accent);
            UpdateSignedBar(arousalFill, arousalNumLabel, state.Arousal, accent);
            UpdateUnsignedBar(speechFill, speechNumLabel, state.SpeechEnergy, accent);
        }

        public void ClearStimulusSelection()
        {
            selectedStimulus = GestureType.None;
            RefreshStimulusStyles();
        }

        private void AddStimulusChip(VisualElement parent, string label, EmotionState emotion, GestureType gesture)
        {
            Button btn = CreateChipButton(label, () => ToggleStimulus(gesture, emotion));
            stimulusButtons[gesture] = btn;
            stimulusEmotions[gesture] = emotion;
            parent.Add(btn);
        }

        private void ToggleStimulus(GestureType gesture, EmotionState emotion)
        {
            if (selectedStimulus == gesture)
            {
                SelectStimulus(GestureType.None, EmotionState.Curious);
            }
            else
            {
                SelectStimulus(gesture, emotion);
            }
        }

        private void SelectStimulus(GestureType gesture, EmotionState emotion)
        {
            selectedStimulus = gesture;
            RefreshStimulusStyles();
            OnStimulusLockChanged?.Invoke(gesture != GestureType.None, emotion, gesture);
        }

        private void RefreshStimulusStyles()
        {
            if (autoStimBtn != null)
            {
                bool autoActive = selectedStimulus == GestureType.None;
                autoStimBtn.style.backgroundColor = autoActive ? new Color(0.14f, 0.46f, 0.76f, 0.92f) : cardBg;
                Color b = autoActive ? ethBlue : borderColor;
                autoStimBtn.style.borderLeftColor = b;
                autoStimBtn.style.borderRightColor = b;
                autoStimBtn.style.borderTopColor = b;
                autoStimBtn.style.borderBottomColor = b;
            }

            foreach (KeyValuePair<GestureType, Button> kv in stimulusButtons)
            {
                bool active = kv.Key == selectedStimulus;
                Button btn = kv.Value;
                if (active)
                {
                    Color accent = AffectiveCatalog.GetAccentColor(stimulusEmotions[kv.Key]);
                    btn.style.backgroundColor = new Color(accent.r * 0.34f, accent.g * 0.34f, accent.b * 0.34f, 0.95f);
                    btn.style.borderLeftColor = accent;
                    btn.style.borderRightColor = accent;
                    btn.style.borderTopColor = accent;
                    btn.style.borderBottomColor = accent;
                }
                else
                {
                    btn.style.backgroundColor = cardBg;
                    btn.style.borderLeftColor = borderColor;
                    btn.style.borderRightColor = borderColor;
                    btn.style.borderTopColor = borderColor;
                    btn.style.borderBottomColor = borderColor;
                }
            }
        }

        private void SelectTransportMode(TransportMode mode)
        {
            currentTransportMode = mode;
            RefreshTransportPanels();
            if (mode == TransportMode.DirectByokLlm)
            {
                EmitByokConfig();
                SetByokPopoverOpen(true);
            }
            else
            {
                SetByokPopoverOpen(false);
            }
            OnTransportModeChanged?.Invoke(mode);
        }

        private void RefreshTransportPanels()
        {
            if (localModeBtn != null)
            {
                localModeBtn.style.backgroundColor = currentTransportMode == TransportMode.LocalDemo
                    ? new Color(0.14f, 0.46f, 0.76f, 0.92f)
                    : cardBg;
            }
            if (backendModeBtn != null)
            {
                backendModeBtn.style.backgroundColor = currentTransportMode == TransportMode.PythonBackend
                    ? new Color(0.10f, 0.56f, 0.44f, 0.92f)
                    : cardBg;
            }
            if (byokModeBtn != null)
            {
                byokModeBtn.style.backgroundColor = currentTransportMode == TransportMode.DirectByokLlm
                    ? new Color(0.46f, 0.34f, 0.78f, 0.92f)
                    : cardBg;
            }
            if (pythonConfigBox != null)
            {
                pythonConfigBox.style.display = currentTransportMode == TransportMode.PythonBackend ? DisplayStyle.Flex : DisplayStyle.None;
            }
            if (byokSummaryBox != null)
            {
                byokSummaryBox.style.display = currentTransportMode == TransportMode.DirectByokLlm ? DisplayStyle.Flex : DisplayStyle.None;
            }
        }

        private void ToggleVoice()
        {
            voiceEnabled = !voiceEnabled;
            if (voiceToggleBtn != null)
            {
                voiceToggleBtn.text = voiceEnabled ? "Voice: ON" : "Voice: OFF";
            }
            OnVoiceToggled?.Invoke(voiceEnabled);
        }

        private void ToggleTelemetry()
        {
            telemetryExpanded = !telemetryExpanded;
            if (telemetryBody != null)
            {
                telemetryBody.style.display = telemetryExpanded ? DisplayStyle.Flex : DisplayStyle.None;
            }
            if (!telemetryExpanded)
            {
                SetByokPopoverOpen(false);
            }
            if (telemetryToggleBtn != null)
            {
                telemetryToggleBtn.text = telemetryExpanded ? "Hide" : "Show";
            }
        }

        private Label AddTranscriptBubble(string speaker, string body, Color speakerColor, Color bubbleBg, string metaTag)
        {
            return AddTranscriptBubble(speaker, body, speakerColor, bubbleBg, metaTag, out _, out _);
        }

        private Label AddTranscriptBubble(
            string speaker,
            string body,
            Color speakerColor,
            Color bubbleBg,
            string metaTag,
            out Label speakerLabelOut,
            out Label metaLabelOut)
        {
            speakerLabelOut = null;
            metaLabelOut = null;
            if (transcriptScroll == null) return null;

            VisualElement card = new VisualElement();
            card.style.backgroundColor = bubbleBg;
            card.style.borderTopLeftRadius = 7;
            card.style.borderTopRightRadius = 7;
            card.style.borderBottomLeftRadius = 7;
            card.style.borderBottomRightRadius = 7;
            card.style.paddingLeft = 9;
            card.style.paddingRight = 9;
            card.style.paddingTop = 6;
            card.style.paddingBottom = 7;
            card.style.marginBottom = 6;

            VisualElement top = new VisualElement();
            top.style.flexDirection = FlexDirection.Row;
            top.style.justifyContent = Justify.SpaceBetween;
            top.style.marginBottom = 2;

            Label sp = new Label(speaker);
            sp.style.fontSize = 9;
            sp.style.unityFontStyleAndWeight = FontStyle.Bold;
            sp.style.letterSpacing = 1.0f;
            sp.style.color = speakerColor;
            speakerLabelOut = sp;
            top.Add(sp);

            if (!string.IsNullOrEmpty(metaTag))
            {
                Label meta = new Label(metaTag);
                meta.style.fontSize = 8;
                meta.style.color = textMuted;
                metaLabelOut = meta;
                top.Add(meta);
            }
            card.Add(top);

            Label txt = new Label(body);
            txt.style.fontSize = 11.5f;
            txt.style.color = textPrimary;
            txt.style.whiteSpace = WhiteSpace.Normal;
            card.Add(txt);

            transcriptScroll.Add(card);
            ScrollToBottom();
            return txt;
        }

        private void ScrollToBottom()
        {
            if (transcriptScroll == null) return;
            transcriptScroll.schedule.Execute(() =>
            {
                transcriptScroll.scrollOffset = new Vector2(0, 10000f);
            });
        }

        private Label AddKeyValueRow(VisualElement parent, string key, string initialVal)
        {
            VisualElement row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.justifyContent = Justify.SpaceBetween;
            row.style.marginBottom = 2;

            Label k = new Label(key);
            k.style.fontSize = 10f;
            k.style.color = textMuted;
            row.Add(k);

            Label v = new Label(initialVal);
            v.style.fontSize = 10f;
            v.style.unityFontStyleAndWeight = FontStyle.Bold;
            v.style.color = textPrimary;
            row.Add(v);

            parent.Add(row);
            return v;
        }

        private VisualElement AddMeterBar(VisualElement parent, string label, out Label valueLabel)
        {
            VisualElement wrap = new VisualElement();
            wrap.style.marginTop = 3;

            VisualElement top = new VisualElement();
            top.style.flexDirection = FlexDirection.Row;
            top.style.justifyContent = Justify.SpaceBetween;
            top.style.marginBottom = 2;

            Label lbl = new Label(label);
            lbl.style.fontSize = 9.5f;
            lbl.style.color = textMuted;
            top.Add(lbl);

            valueLabel = new Label("0.00");
            valueLabel.style.fontSize = 9.5f;
            valueLabel.style.color = textPrimary;
            top.Add(valueLabel);
            wrap.Add(top);

            VisualElement track = new VisualElement();
            track.style.height = 4;
            track.style.backgroundColor = new Color(0.10f, 0.14f, 0.22f, 0.95f);
            track.style.borderTopLeftRadius = 2;
            track.style.borderTopRightRadius = 2;
            track.style.borderBottomLeftRadius = 2;
            track.style.borderBottomRightRadius = 2;
            track.style.overflow = Overflow.Hidden;

            VisualElement fill = new VisualElement();
            fill.style.height = Length.Percent(100);
            fill.style.width = Length.Percent(50);
            fill.style.backgroundColor = ethBlue;
            track.Add(fill);
            wrap.Add(track);

            parent.Add(wrap);
            return fill;
        }

        private static void UpdateSignedBar(VisualElement fill, Label numLabel, float value, Color accent)
        {
            if (fill == null || numLabel == null) return;
            float pct = Mathf.Clamp01((value + 1f) * 0.5f) * 100f;
            fill.style.width = Length.Percent(pct);
            fill.style.backgroundColor = accent;
            numLabel.text = (value >= 0f ? "+" : "") + value.ToString("F2");
        }

        private static void UpdateUnsignedBar(VisualElement fill, Label numLabel, float value, Color accent)
        {
            if (fill == null || numLabel == null) return;
            float pct = Mathf.Clamp01(value) * 100f;
            fill.style.width = Length.Percent(pct);
            fill.style.backgroundColor = accent;
            numLabel.text = Mathf.RoundToInt(pct) + "%";
        }

        private VisualElement CreateGlassPanel()
        {
            VisualElement panel = new VisualElement();
            panel.style.backgroundColor = panelBg;
            panel.style.borderTopLeftRadius = 11;
            panel.style.borderTopRightRadius = 11;
            panel.style.borderBottomLeftRadius = 11;
            panel.style.borderBottomRightRadius = 11;
            panel.style.borderLeftWidth = 1;
            panel.style.borderRightWidth = 1;
            panel.style.borderTopWidth = 1;
            panel.style.borderBottomWidth = 1;
            panel.style.borderLeftColor = borderColor;
            panel.style.borderRightColor = borderColor;
            panel.style.borderTopColor = borderColor;
            panel.style.borderBottomColor = borderColor;
            return panel;
        }

        private Button CreateChipButton(string text, Action onClick)
        {
            Button btn = new Button(onClick);
            btn.text = text;
            btn.style.fontSize = 9.5f;
            btn.style.color = textPrimary;
            btn.style.backgroundColor = cardBg;
            btn.style.paddingLeft = 7;
            btn.style.paddingRight = 7;
            btn.style.paddingTop = 3;
            btn.style.paddingBottom = 3;
            btn.style.marginRight = 5;
            btn.style.marginBottom = 4;
            btn.style.borderTopLeftRadius = 6;
            btn.style.borderTopRightRadius = 6;
            btn.style.borderBottomLeftRadius = 6;
            btn.style.borderBottomRightRadius = 6;
            btn.style.borderLeftWidth = 1;
            btn.style.borderRightWidth = 1;
            btn.style.borderTopWidth = 1;
            btn.style.borderBottomWidth = 1;
            btn.style.borderLeftColor = borderColor;
            btn.style.borderRightColor = borderColor;
            btn.style.borderTopColor = borderColor;
            btn.style.borderBottomColor = borderColor;
            return btn;
        }

        private void StyleTextField(TextField field)
        {
            field.style.marginLeft = 0;
            field.style.marginTop = 0;
            field.style.marginBottom = 0;
            VisualElement input = field.Q("unity-text-input");
            if (input != null)
            {
                input.style.backgroundColor = new Color(0.03f, 0.045f, 0.075f, 0.96f);
                input.style.color = textPrimary;
                input.style.borderTopLeftRadius = 6;
                input.style.borderTopRightRadius = 6;
                input.style.borderBottomLeftRadius = 6;
                input.style.borderBottomRightRadius = 6;
                input.style.borderLeftWidth = 1;
                input.style.borderRightWidth = 1;
                input.style.borderTopWidth = 1;
                input.style.borderBottomWidth = 1;
                input.style.borderLeftColor = borderColor;
                input.style.borderRightColor = borderColor;
                input.style.borderTopColor = borderColor;
                input.style.borderBottomColor = borderColor;
                input.style.paddingLeft = 8;
                input.style.paddingRight = 8;
                input.style.paddingTop = 2;
                input.style.paddingBottom = 2;
                input.style.unityTextAlign = TextAnchor.MiddleLeft;
            }
        }

        private void RegisterHoverGuard(VisualElement panel)
        {
            panel.RegisterCallback<PointerEnterEvent>(_ => hoveredPanels++);
            panel.RegisterCallback<PointerLeaveEvent>(_ => hoveredPanels = Mathf.Max(0, hoveredPanels - 1));
        }
    }
}
