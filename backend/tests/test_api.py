from fastapi.testclient import TestClient

from eidos_backend.app import create_app
from eidos_backend.config import Settings
from eidos_backend.schemas import AffectSnapshot, LlmStructuredTurn


def _test_settings(api_key: str = "") -> Settings:
    return Settings(
        llm_api_key=api_key,
        llm_base_url="https://api.openai.com/v1",
        llm_model="gpt-4o-mini",
        cors_origins=("*",),
        max_history_turns=6,
        llm_timeout_sec=5.0,
    )


class _FakeLlmClient:
    def __init__(self, turn: LlmStructuredTurn | None = None, should_fail: bool = False) -> None:
        self._turn = turn
        self._should_fail = should_fail
        self.calls: list[tuple[str, int]] = []

    async def generate_turn(
        self,
        user_message: str,
        history: list[dict[str, str]],
        current_affect: AffectSnapshot | None,
    ) -> LlmStructuredTurn:
        self.calls.append((user_message, len(history)))
        if self._should_fail:
            raise TimeoutError("upstream timeout")
        assert self._turn is not None
        return self._turn


def test_health_reports_simulated_fallback_without_key() -> None:
    client = TestClient(create_app(settings=_test_settings(api_key="")))
    response = client.get("/health")
    assert response.status_code == 200
    body = response.json()
    assert body["status"] == "ok"
    assert body["llm_configured"] is False
    assert body["mode"] == "fallback_simulated"


def test_fallback_chat_schema_and_session_memory() -> None:
    client = TestClient(create_app(settings=_test_settings(api_key="")))

    r1 = client.post(
        "/api/chat",
        json={
            "session_id": "sess-1",
            "message": "Explain spacetime curvature like Digital Einstein.",
            "current_affect": {"emotion": "curious", "valence": 0.2, "arousal": 0.1},
        },
    )
    assert r1.status_code == 200
    assert "X-Process-Time-Ms" in r1.headers
    b1 = r1.json()
    assert b1["simulated"] is True
    assert b1["provider"] == "python_rule_fallback"
    assert b1["emotion"] == "curious"
    assert b1["gesture"] == "explain"
    assert -1.0 <= b1["valence"] <= 1.0
    assert -1.0 <= b1["arousal"] <= 1.0
    assert len(b1["speech_cadence"]) >= 10
    assert b1["memory_turns"] == 1

    r2 = client.post(
        "/api/chat",
        json={
            "session_id": "sess-1",
            "message": "I feel overwhelmed by deadlines today.",
        },
    )
    assert r2.status_code == 200
    b2 = r2.json()
    assert b2["emotion"] == "empathetic"
    assert b2["gesture"] == "empathy"
    assert b2["memory_turns"] == 2

    reset = client.post("/api/sessions/sess-1/reset")
    assert reset.status_code == 200
    assert reset.json()["cleared"] is True


def test_live_llm_client_path_sets_simulated_false_and_passes_history() -> None:
    fake = _FakeLlmClient(
        turn=LlmStructuredTurn(
            reply="Spacetime geometry bends in response to mass-energy density.",
            emotion="joyful",
            valence=1.4,
            arousal=0.6,
            gesture="explain",
            intensity=0.9,
        )
    )
    client = TestClient(create_app(settings=_test_settings(api_key="test-key"), llm_client=fake))

    health = client.get("/health").json()
    assert health["llm_configured"] is True
    assert health["mode"] == "live_llm"

    first = client.post(
        "/api/chat",
        json={
            "session_id": "llm-sess",
            "message": "Hello!",
            "current_affect": {"emotion": "neutral", "valence": 0.0, "arousal": 0.0},
        },
    ).json()
    assert first["simulated"] is False
    assert first["provider"] == "llm:gpt-4o-mini"
    assert -1.0 <= first["valence"] <= 1.0
    assert first["memory_turns"] == 1

    second = client.post(
        "/api/chat",
        json={"session_id": "llm-sess", "message": "Tell me more."},
    ).json()
    assert second["memory_turns"] == 2
    assert fake.calls[0][1] == 0
    assert fake.calls[1][1] == 2


def test_llm_failure_falls_back_gracefully() -> None:
    fake = _FakeLlmClient(should_fail=True)
    client = TestClient(create_app(settings=_test_settings(api_key="test-key"), llm_client=fake))

    resp = client.post(
        "/api/chat",
        json={"session_id": "err-sess", "message": "Hello there!"},
    )
    assert resp.status_code == 200
    body = resp.json()
    assert body["simulated"] is True
    assert body["provider"] == "python_rule_fallback"
    assert len(body["reply"]) > 10
