# EIDOS-01 — Embodied Interactive Dialogue & Affective Synthesis Prototype

**[Live WebGL Demo (GitHub Pages)](https://mrpetrkol.github.io/embodied-ai-demo/)**

![EIDOS-01 Speaking & Open Presentation Gesture](media/eidos_dialogue.png)

**EIDOS-01** is a compact, full-stack embodied AI avatar prototype built with **Unity 6 (URP + C# + UI Toolkit)** and a **Python FastAPI** dialogue backend. It demonstrates real-time affective character animation, decoupled LLM orchestration, explicit simulation-vs-AI telemetry, and static WebGL deployment suitable for GitHub Pages.

| Warm Affective Shift (Joyful) | Live Python FastAPI Integration |
| :---: | :---: |
| ![Joyful Crescent Eyes & Circumplex Trajectory](media/eidos_joyful.png) | ![Live Unity-to-Python Turn Verification](media/eidos_backend_live.png) |

---

## Architecture

The system cleanly separates the **60 FPS real-time character motor loop** (Unity C#) from **asynchronous dialogue & LLM inference** (Python FastAPI) across a strict JSON contract:

```mermaid
flowchart LR
    subgraph Unity["Unity 6 URP Frontend (WebGL / Editor)"]
        HUD["EidosHudController\n(UI Toolkit + Painter2D Circumplex)"]
        ORCH["EidosOrchestrator\n(Turn Lifecycle & Streaming)"]
        LOCAL["SimulatedDialogueEngine\n(Offline Standalone Demo)"]
        HTTP["DialogueBackendClient\n(UnityWebRequest REST)"]
        ASM["AffectiveStateMachine\n(2D Valence-Arousal Dynamics)"]
        BODY["AvatarBodyController\n(Animator + 2-Bone Arm IK + Gaze)"]
        FACE["AvatarFacialRig\n(Visor Eyes, Brows, Vocal Bars, Core)"]
        STAGE["StudioStageController\n(Orbit Cam + Affective Lighting)"]

        HUD <--> ORCH
        ORCH --> LOCAL
        ORCH --> HTTP
        ORCH --> ASM
        ASM --> BODY
        ASM --> FACE
        ASM --> STAGE
        ASM --> HUD
    end

    subgraph Python["Python FastAPI Backend (Optional Live Service)"]
        API["FastAPI App\n(/health, /api/chat, /reset)"]
        MEM["SessionMemoryStore\n(Bounded Rolling History)"]
        LLM["OpenAICompatibleClient\n(Structured JSON Output)"]
        FALLBACK["Deterministic Fallback\n(Transparent Rule Engine)"]
        VAL["Pydantic v2 Validation\n& Affect Smoothing"]

        API --> MEM
        API --> LLM
        API --> FALLBACK
        LLM --> VAL
        FALLBACK --> VAL
    end

    HTTP <-->|"JSON over HTTP (CORS)"| API
```

### Key Implementation Highlights

- **Continuous Affective Dynamics (`AffectiveStateMachine.cs`)**: Models affect on Russell's 2D **Valence–Arousal** circumplex (`[-1, 1] x [-1, 1]`) with exponential smoothing, homeostatic idle drift, and a rolling trajectory rendered live via UI Toolkit's vector `Painter2D`.
- **Hybrid Procedural + Skeletal Animation (`AvatarBodyController.cs`)**: Layers real-time cursor/camera gaze tracking, cognitive gaze aversion during `Thinking`, respiratory spine modulation, and an **analytical two-bone arm IK solver** on top of Unity's humanoid `Animator` (`LateUpdate`), avoiding fragile baked clip transitions.
- **Expressive Affective Facial Rig (`AvatarFacialRig.cs`)**: Drives Poisson-timed blinking, gaze-coupled pupil saccades, valence-curved happy eye crescents, articulated floating brows, a 7-band vocal energy mouth waveform synchronized to reply cadence, and an emissive chest resonance core.
- **Decoupled Python LLM Backend (`backend/eidos_backend/`)**: Built with FastAPI, Pydantic v2, and async `httpx` (managed via `uv`). Supports any OpenAI-compatible Chat Completions endpoint (`OPENAI_API_KEY` / `EIDOS_LLM_API_KEY`, OpenRouter, vLLM, or local Ollama) with strict structured JSON validation, bounded multi-turn session memory, per-request latency headers (`X-Process-Time-Ms`), and resilient automatic fallback.

---

## Simulated vs. Live AI Behavior

The UI header and telemetry panel always indicate the active inference source explicitly:

| Mode Badge | Active Engine | Network / Credentials | Behavior |
| :--- | :--- | :--- | :--- |
| **`SIMULATED LOCAL`** | C# `SimulatedDialogueEngine` | None (works offline & on static GitHub Pages) | Deterministic intent-matched dialogue, simulated thinking delay, and affective trajectories. |
| **`PYTHON SIMULATED`** | Python `python_rule_fallback` | Local FastAPI server, **no API key** | Real HTTP round-trip, rolling session memory, and Pydantic validation using server-side rules. |
| **`LIVE: <MODEL>`** | Python `OpenAICompatibleClient` | Local FastAPI server + server-side `EIDOS_LLM_API_KEY` | Recommended production path: real LLM replies and structured affect while keeping credentials strictly server-side. |
| **`LIVE BYOK: <MODEL>`** | Direct browser `BYOK LLM` tab | User-entered endpoint + ephemeral session key (or local Ollama) | Optional reviewer test mode in the GUI: API key stays strictly in tab RAM (never saved, logged, or bundled in source/build). |

No API keys are ever stored in Unity C# code, scene assets, browser storage, or the WebGL build.

---

## Repository Structure

```text
.
├── backend/                     Python FastAPI LLM & affective state service (uv)
│   ├── eidos_backend/
│   │   ├── app.py               FastAPI endpoints, CORS, latency middleware
│   │   ├── config.py            Environment-based server configuration
│   │   ├── schemas.py           Strict Pydantic v2 request/response contracts
│   │   ├── llm.py               Async OpenAI-compatible structured JSON client
│   │   ├── affect.py            Affect smoothing, speech cadence & fallback rules
│   │   └── memory.py            Bounded per-session conversation memory
│   ├── tests/test_api.py        Automated pytest suite (fallback, live LLM mock, error handling)
│   ├── pyproject.toml
│   └── .env.example
├── unity/
│   └── Assets/EmbodiedAI/       Clean Unity C# source scripts & scene builder reference
├── docs/                        Static WebGL build ready for GitHub Pages hosting
├── media/                       Verified screenshots captured directly from Unity Play Mode
└── README.md
```

---

## Quick Start

### 1. Run the Standalone Web Demo (Zero Backend Required)

Serve the static WebGL build in `docs/` locally:

```bash
python3 -m http.server 8080 --directory docs
```

Then open `http://localhost:8080` in a WebGL2-capable browser. Drag the viewport to orbit the camera, scroll to zoom, click any **Behavior Stimulus** chip, or converse using the prompt chips and chat bar.

To host on **GitHub Pages**, configure repository **Settings → Pages → Deploy from branch → `main` / `/docs`**. The build uses Gzip with Unity's JS decompression fallback enabled, requiring no custom server headers.

### 2. Run the Python FastAPI Backend & Tests

```bash
cd backend
uv sync
uv run pytest -v
```

Start the API server in transparent fallback mode (no key required):

```bash
uv run uvicorn eidos_backend.app:app --host 127.0.0.1 --port 8000
```

Or enable a live OpenAI-compatible LLM (strictly server-side):

```bash
export EIDOS_LLM_API_KEY="your-api-key"
export EIDOS_LLM_MODEL="gpt-4o-mini"
export EIDOS_LLM_BASE_URL="https://api.openai.com/v1"
uv run uvicorn eidos_backend.app:app --host 127.0.0.1 --port 8000
```

In the EIDOS-01 UI (**Inference Transport** panel), switch to **Python API**, verify the URL (`http://localhost:8000`), and click **Ping**.

---

## Current Limitations & Next Steps

- **Speech & Lip-Sync**: WebGL responses are spoken via a custom `.jslib` interop bridge (`WebVoiceBridge.cs` + `EidosWebSpeech.jslib`) driving the browser's Web Speech API with affect-modulated pitch and speaking rate (plus an automatic Web Audio formant fallback when browser voices are unavailable), toggled via **Voice: ON/OFF** in the header. Mouth motion uses word-boundary impulses and text-derived cadence rather than neural TTS with phoneme/viseme blendshape alignment.
- **Character Fidelity**: Uses a stylized research humanoid armature with a procedural OLED visor rather than a high-resolution photorealistic head with FACS blendshapes, keeping WebGL bundle size small and expressive readability high.
- **Streaming Transport**: Unity currently communicates over request/response REST (`POST /api/chat`) and simulates progressive text reveal; production low-latency installations (such as Digital Einstein at live events) would upgrade to WebSocket / Server-Sent Events streaming for sub-500 ms time-to-first-audio.
- **Browser Mixed-Content Note**: When hosted over HTTPS on GitHub Pages, browsers allow connecting to `http://localhost:8000` on loopback, while remote backends require HTTPS.
