from collections import OrderedDict
from dataclasses import dataclass, field


@dataclass
class SessionRecord:
    messages: list[dict[str, str]] = field(default_factory=list)
    last_valence: float = 0.2
    last_arousal: float = 0.1
    turn_count: int = 0


class SessionMemoryStore:
    def __init__(self, max_turns: int = 12, max_sessions: int = 256) -> None:
        self._max_turns = max_turns
        self._max_sessions = max_sessions
        self._sessions: OrderedDict[str, SessionRecord] = OrderedDict()

    def get_or_create(self, session_id: str) -> SessionRecord:
        record = self._sessions.get(session_id)
        if record is None:
            record = SessionRecord()
            self._sessions[session_id] = record
            if len(self._sessions) > self._max_sessions:
                self._sessions.popitem(last=False)
        else:
            self._sessions.move_to_end(session_id)
        return record

    def append_turn(
        self,
        session_id: str,
        user_message: str,
        assistant_reply: str,
        valence: float,
        arousal: float,
    ) -> int:
        record = self.get_or_create(session_id)
        record.messages.append({"role": "user", "content": user_message})
        record.messages.append({"role": "assistant", "content": assistant_reply})
        max_messages = self._max_turns * 2
        if len(record.messages) > max_messages:
            record.messages = record.messages[-max_messages:]
        record.last_valence = valence
        record.last_arousal = arousal
        record.turn_count += 1
        return record.turn_count

    def get_history(self, session_id: str) -> list[dict[str, str]]:
        record = self._sessions.get(session_id)
        if record is None:
            return []
        return list(record.messages)

    def reset(self, session_id: str) -> bool:
        return self._sessions.pop(session_id, None) is not None
