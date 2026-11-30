from typing import Literal
from pydantic import BaseModel, Field, field_validator


EmotionLabel = Literal[
    "neutral",
    "curious",
    "joyful",
    "thoughtful",
    "empathetic",
    "surprised",
    "skeptical",
]

GestureLabel = Literal[
    "greet",
    "explain",
    "ponder",
    "agree",
    "empathy",
    "surprise",
    "skeptical",
    "listen",
]


class AffectSnapshot(BaseModel):
    emotion: str = "curious"
    valence: float = Field(default=0.2, ge=-1.0, le=1.0)
    arousal: float = Field(default=0.1, ge=-1.0, le=1.0)


class ChatRequest(BaseModel):
    session_id: str = Field(min_length=1, max_length=128)
    message: str = Field(min_length=1, max_length=2000)
    current_affect: AffectSnapshot | None = None

    @field_validator("message")
    @classmethod
    def strip_message(cls, value: str) -> str:
        cleaned = value.strip()
        if not cleaned:
            raise ValueError("message must not be blank")
        return cleaned


class LlmStructuredTurn(BaseModel):
    reply: str = Field(min_length=1, max_length=1200)
    emotion: EmotionLabel = "curious"
    valence: float = 0.25
    arousal: float = 0.15
    gesture: GestureLabel = "explain"
    intensity: float = 0.78

    @field_validator("valence", "arousal", mode="before")
    @classmethod
    def clamp_signed(cls, value: float) -> float:
        return max(-1.0, min(1.0, float(value)))

    @field_validator("intensity", mode="before")
    @classmethod
    def clamp_unit(cls, value: float) -> float:
        return max(0.0, min(1.0, float(value)))


class ChatResponse(BaseModel):
    reply: str
    emotion: EmotionLabel
    valence: float = Field(ge=-1.0, le=1.0)
    arousal: float = Field(ge=-1.0, le=1.0)
    gesture: GestureLabel
    intensity: float = Field(ge=0.0, le=1.0)
    speech_cadence: list[float]
    provider: str
    simulated: bool
    latency_ms: int = Field(ge=0)
    memory_turns: int = Field(ge=0)


class HealthResponse(BaseModel):
    status: str
    service: str
    llm_configured: bool
    model: str
    mode: str


class SessionResetResponse(BaseModel):
    session_id: str
    cleared: bool
