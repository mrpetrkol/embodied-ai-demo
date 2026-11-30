from eidos_backend.schemas import AffectSnapshot, LlmStructuredTurn


def smooth_affect(
    previous: AffectSnapshot | None,
    target_valence: float,
    target_arousal: float,
    blend: float = 0.78,
) -> tuple[float, float]:
    if previous is None:
        return round(target_valence, 3), round(target_arousal, 3)
    valence = previous.valence * (1.0 - blend) + target_valence * blend
    arousal = previous.arousal * (1.0 - blend) + target_arousal * blend
    return round(max(-1.0, min(1.0, valence)), 3), round(max(-1.0, min(1.0, arousal)), 3)


def build_speech_cadence(reply: str) -> list[float]:
    words = [w for w in reply.split() if w]
    if not words:
        return [0.4, 0.7, 0.5, 0.3]
    sample_count = max(10, min(40, len(words)))
    cadence: list[float] = []
    for idx in range(sample_count):
        word = words[min(len(words) - 1, (idx * len(words)) // sample_count)]
        if word.endswith((".", ",", "!", "?", ";", ":")):
            cadence.append(0.22)
        else:
            energy = 0.45 + min(1.0, len(word) / 9.0) * 0.50
            cadence.append(round(max(0.32, min(0.96, energy)), 3))
    return cadence


def _matches(text: str, *keywords: str) -> bool:
    return any(keyword in text for keyword in keywords)


def generate_fallback_turn(message: str, turn_index: int) -> LlmStructuredTurn:
    lower = message.lower()

    if _matches(lower, "hello", "hi ", "hey", "greet", "introduce", "who are you"):
        return LlmStructuredTurn(
            reply="Hello from the Python FastAPI service. No live LLM API key is configured right now, so I am serving a deterministic structured response while keeping the exact same JSON affect-and-gesture protocol that Unity consumes.",
            emotion="joyful",
            valence=0.72,
            arousal=0.48,
            gesture="greet",
            intensity=0.84,
        )

    if _matches(lower, "einstein", "relativity", "spacetime", "gravity", "physics", "quantum"):
        return LlmStructuredTurn(
            reply="General relativity reframes gravity as spacetime curvature driven by energy-momentum. Delivering concepts like this through an embodied digital character combines server-side dialogue reasoning with real-time Unity gaze, posture, and co-speech gestures.",
            emotion="curious",
            valence=0.56,
            arousal=0.44,
            gesture="explain",
            intensity=0.88,
        )

    if _matches(lower, "emotion", "affect", "valence", "arousal", "circumplex", "mood"):
        return LlmStructuredTurn(
            reply="The Python backend validates every turn into bounded valence-arousal coordinates and a gesture label before Unity integrates them dynamically. That keeps affective transitions smooth even across unpredictable LLM outputs.",
            emotion="thoughtful",
            valence=0.32,
            arousal=0.14,
            gesture="explain",
            intensity=0.80,
        )

    if _matches(lower, "overwhelmed", "stressed", "tired", "sad", "anxious", "worried", "deadline"):
        return LlmStructuredTurn(
            reply="That sounds genuinely intense. Breaking the work into small, verifiable milestones usually reduces cognitive load quickly—take one clean step at a time.",
            emotion="empathetic",
            valence=0.42,
            arousal=-0.42,
            gesture="empathy",
            intensity=0.86,
        )

    if _matches(lower, "surpris", "amazing", "wow", "unexpected", "fact"):
        return LlmStructuredTurn(
            reply="Measuring backend inference latency on every turn allows Unity to hold a natural pondering pose with upward gaze aversion while waiting for tokens, making network round trips feel intentional instead of frozen.",
            emotion="surprised",
            valence=0.46,
            arousal=0.84,
            gesture="surprise",
            intensity=0.90,
        )

    if _matches(lower, "host", "github.io", "github pages", "static", "leak", "privacy", "credential", "key"):
        return LlmStructuredTurn(
            reply="This interface is designed for static hosting on GitHub Pages with zero embedded API keys. Standalone mode runs locally in WebAssembly, while live LLM calls stay strictly server-side through this Python FastAPI backend—or via an optional, session-only key entered manually in the browser.",
            emotion="thoughtful",
            valence=0.38,
            arousal=0.18,
            gesture="explain",
            intensity=0.82,
        )

    if _matches(lower, "llm", "simulated", "fake", "skeptic", "limit", "wrong", "backend"):
        return LlmStructuredTurn(
            reply="Right now this Python backend is running its transparent rule-based fallback because EIDOS_LLM_API_KEY is unset. Export an OpenAI-compatible API key in the server environment to switch immediately to live LLM inference without rebuilding Unity.",
            emotion="skeptical",
            valence=-0.18,
            arousal=0.22,
            gesture="skeptical",
            intensity=0.78,
        )

    if _matches(lower, "thank", "great", "awesome", "nice", "good", "agree"):
        return LlmStructuredTurn(
            reply="Glad that helped! Positive cues guide the valence-arousal trajectory upward while reinforcing open, responsive body language.",
            emotion="joyful",
            valence=0.80,
            arousal=0.50,
            gesture="agree",
            intensity=0.84,
        )

    return LlmStructuredTurn(
        reply=f"Python backend received turn #{turn_index + 1}. Set EIDOS_LLM_API_KEY on the server to route this exact structured dialogue contract through a live language model; until then, this response is transparently flagged as simulated fallback.",
        emotion="curious" if turn_index % 2 == 0 else "thoughtful",
        valence=0.28,
        arousal=0.12,
        gesture="explain" if turn_index % 2 == 0 else "ponder",
        intensity=0.74,
    )
