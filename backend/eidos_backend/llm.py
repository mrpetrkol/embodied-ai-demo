import json
import httpx

from eidos_backend.config import Settings
from eidos_backend.schemas import AffectSnapshot, LlmStructuredTurn


SYSTEM_PROMPT = (
    "You are EIDOS-01, an articulate embodied AI research avatar developed as an interactive prototype "
    "inspired by ETH Zurich's Digital Character AI and Digital Einstein platforms. "
    "Respond concisely in 2 to 4 clear, natural spoken sentences suitable for a real-time conversational avatar. "
    "You MUST return valid JSON with exact keys: "
    "reply (string), "
    "emotion (one of: neutral, curious, joyful, thoughtful, empathetic, surprised, skeptical), "
    "valence (float from -1.0 to 1.0), "
    "arousal (float from -1.0 to 1.0), "
    "gesture (one of: greet, explain, ponder, agree, empathy, surprise, skeptical, listen), "
    "intensity (float from 0.2 to 1.0)."
)


class OpenAICompatibleClient:
    def __init__(self, settings: Settings) -> None:
        self._settings = settings

    async def generate_turn(
        self,
        user_message: str,
        history: list[dict[str, str]],
        current_affect: AffectSnapshot | None,
    ) -> LlmStructuredTurn:
        affect_context = ""
        if current_affect is not None:
            affect_context = (
                f" Current avatar affect: emotion={current_affect.emotion}, "
                f"valence={current_affect.valence:.2f}, arousal={current_affect.arousal:.2f}."
            )

        messages: list[dict[str, str]] = [
            {"role": "system", "content": SYSTEM_PROMPT + affect_context},
            *history,
            {"role": "user", "content": user_message},
        ]

        headers = {
            "Authorization": f"Bearer {self._settings.llm_api_key}",
            "Content-Type": "application/json",
        }
        payload = {
            "model": self._settings.llm_model,
            "messages": messages,
            "temperature": 0.65,
            "max_tokens": 320,
            "response_format": {"type": "json_object"},
        }

        async with httpx.AsyncClient(timeout=self._settings.llm_timeout_sec) as client:
            response = await client.post(
                f"{self._settings.llm_base_url}/chat/completions",
                headers=headers,
                json=payload,
            )
            response.raise_for_status()
            data = response.json()

        content = data["choices"][0]["message"]["content"]
        parsed_json = _extract_json_object(content)
        return LlmStructuredTurn.model_validate(parsed_json)


def _extract_json_object(raw_content: str) -> dict:
    text = raw_content.strip()
    if text.startswith("```"):
        lines = text.splitlines()
        if lines and lines[0].startswith("```"):
            lines = lines[1:]
        if lines and lines[-1].strip() == "```":
            lines = lines[:-1]
        text = "\n".join(lines).strip()
    return json.loads(text)
