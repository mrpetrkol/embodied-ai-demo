from dataclasses import dataclass
import os


@dataclass(frozen=True)
class Settings:
    llm_api_key: str
    llm_base_url: str
    llm_model: str
    cors_origins: tuple[str, ...]
    max_history_turns: int
    llm_timeout_sec: float

    @property
    def llm_configured(self) -> bool:
        return bool(self.llm_api_key.strip())


def load_settings() -> Settings:
    api_key = os.getenv("EIDOS_LLM_API_KEY") or os.getenv("OPENAI_API_KEY") or ""
    base_url = (os.getenv("EIDOS_LLM_BASE_URL") or "https://api.openai.com/v1").rstrip("/")
    model = os.getenv("EIDOS_LLM_MODEL") or "gpt-4o-mini"
    raw_origins = os.getenv("EIDOS_CORS_ORIGINS") or "*"
    origins = tuple(item.strip() for item in raw_origins.split(",") if item.strip()) or ("*",)
    max_turns = max(2, int(os.getenv("EIDOS_MAX_HISTORY_TURNS") or "12"))
    timeout = max(2.0, float(os.getenv("EIDOS_LLM_TIMEOUT_SEC") or "15.0"))
    return Settings(
        llm_api_key=api_key,
        llm_base_url=base_url,
        llm_model=model,
        cors_origins=origins,
        max_history_turns=max_turns,
        llm_timeout_sec=timeout,
    )
