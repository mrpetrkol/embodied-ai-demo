import logging
import time
from fastapi import FastAPI, Request
from fastapi.middleware.cors import CORSMiddleware

from eidos_backend.affect import (
    build_speech_cadence,
    generate_fallback_turn,
    smooth_affect,
)
from eidos_backend.config import Settings, load_settings
from eidos_backend.llm import OpenAICompatibleClient
from eidos_backend.memory import SessionMemoryStore
from eidos_backend.schemas import (
    ChatRequest,
    ChatResponse,
    HealthResponse,
    SessionResetResponse,
)

logger = logging.getLogger("eidos_backend")


def create_app(
    settings: Settings | None = None,
    llm_client: OpenAICompatibleClient | None = None,
) -> FastAPI:
    cfg = settings or load_settings()
    store = SessionMemoryStore(max_turns=cfg.max_history_turns)
    client = llm_client or (OpenAICompatibleClient(cfg) if cfg.llm_configured else None)

    app = FastAPI(title="EIDOS-01 Dialogue & Affective Backend", version="0.1.0")
    app.add_middleware(
        CORSMiddleware,
        allow_origins=list(cfg.cors_origins),
        allow_credentials=False,
        allow_methods=["GET", "POST", "OPTIONS"],
        allow_headers=["*"],
    )

    @app.middleware("http")
    async def attach_timing_header(request: Request, call_next):
        started = time.perf_counter()
        response = await call_next(request)
        elapsed_ms = int((time.perf_counter() - started) * 1000)
        response.headers["X-Process-Time-Ms"] = str(elapsed_ms)
        return response

    @app.get("/health", response_model=HealthResponse)
    async def health() -> HealthResponse:
        llm_active = client is not None
        return HealthResponse(
            status="ok",
            service="eidos-backend",
            llm_configured=llm_active,
            model=cfg.llm_model if llm_active else "none",
            mode="live_llm" if llm_active else "fallback_simulated",
        )

    @app.post("/api/chat", response_model=ChatResponse)
    async def chat(request: ChatRequest) -> ChatResponse:
        started = time.perf_counter()
        history = store.get_history(request.session_id)
        record = store.get_or_create(request.session_id)

        simulated = True
        provider = "python_rule_fallback"
        structured = None

        if client is not None:
            try:
                structured = await client.generate_turn(
                    user_message=request.message,
                    history=history,
                    current_affect=request.current_affect,
                )
                simulated = False
                provider = f"llm:{cfg.llm_model}"
            except Exception as exc:
                logger.warning("LLM inference failed, falling back to local rules: %s", exc)

        if structured is None:
            structured = generate_fallback_turn(request.message, record.turn_count)
            simulated = True
            provider = "python_rule_fallback"

        valence, arousal = smooth_affect(
            request.current_affect,
            structured.valence,
            structured.arousal,
        )
        memory_turns = store.append_turn(
            session_id=request.session_id,
            user_message=request.message,
            assistant_reply=structured.reply,
            valence=valence,
            arousal=arousal,
        )
        latency_ms = max(1, int((time.perf_counter() - started) * 1000))

        return ChatResponse(
            reply=structured.reply,
            emotion=structured.emotion,
            valence=valence,
            arousal=arousal,
            gesture=structured.gesture,
            intensity=round(structured.intensity, 3),
            speech_cadence=build_speech_cadence(structured.reply),
            provider=provider,
            simulated=simulated,
            latency_ms=latency_ms,
            memory_turns=memory_turns,
        )

    @app.post("/api/sessions/{session_id}/reset", response_model=SessionResetResponse)
    async def reset_session(session_id: str) -> SessionResetResponse:
        cleared = store.reset(session_id)
        return SessionResetResponse(session_id=session_id, cleared=cleared)

    return app


app = create_app()
