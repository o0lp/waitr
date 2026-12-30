"""How a wait ended, as text for a log or a bug report. It is the same in every language, see spec/."""

from __future__ import annotations

import math
from collections import deque
from collections.abc import Callable, Iterator
from contextlib import contextmanager
from contextvars import ContextVar
from dataclasses import dataclass

_MAX_LENGTH = 1000
_MAX_ITEMS = 10


@dataclass(frozen=True)
class WaitReport:
    """What a wait was for, how long it took, how often it checked, and what it saw last.

    The last value and the last error are written as they are. Don't wait for a value that has a secret in it,
    or leave the report out of your logs then.
    """

    description: str
    timeout: float
    """The longest wait in seconds, or ``math.inf``."""
    interval: float
    """The seconds between two attempts."""
    elapsed: float
    """The seconds that the wait took."""
    attempts: int
    succeeded: bool
    timed_out: bool
    """If it neither succeeded nor timed out, it was cancelled or ended by ``last_error``."""
    last_value: str | None = None
    """The last value that did not match. None for True, False and an object without a text of its own."""
    last_error: str | None = None
    """The error that ended the wait, or the ignored one of the last attempt."""

    def to_bug_report(self) -> str:
        """Writes a bug report in Markdown that can be pasted into a work item without editing."""
        title = "Waited" if self.succeeded else "Timed out waiting" if self.timed_out else "Stopped waiting"
        has_limit = math.isfinite(self.timeout)
        limit = f"for at most {_duration(self.timeout)}" if has_limit else "without a limit"
        within = f" within {_duration(self.timeout)}" if has_limit else ""
        parts = [
            f"# {title} for {' '.join(filter(None, self.description.splitlines()))}",
            "## Steps to reproduce",
            f"Wait for {self.description}, {limit}. Check every {_duration(self.interval)}.",
            "## Expected result",
            f"The wait for {self.description} succeeds{within}.",
            "## Actual result",
            f"The wait {self._outcome()}.",
        ]
        for name, value in (("Last value", self.last_value), ("Last error", self.last_error)):
            if value is not None:
                fence = "````" if "```" in value else "```"
                parts += [f"**{name}:**", f"{fence}text\n{value}\n{fence}"]
        return "\n\n".join(parts)

    def __str__(self) -> str:
        text = f"Waited for {self.description}: {self._outcome()}."
        if self.last_value is not None:
            text += f" Last value: {self.last_value}"
        if self.last_error is not None:
            text += f"{' ' if self.last_value is None else chr(10)}Last error: {self.last_error}"
        return text

    def _outcome(self) -> str:
        verb = "succeeded" if self.succeeded else "timed out" if self.timed_out else "was stopped"
        return f"{verb} after {_duration(self.elapsed)}, {_count(self.attempts, 'attempt')}"


_recorder: ContextVar[Callable[[WaitReport], object] | None] = ContextVar("waitr_recorder", default=None)


@contextmanager
def record(on_wait: Callable[[WaitReport], object] | None = None) -> Iterator[list[WaitReport]]:
    """Lists every wait of this test inside the block, also one that succeeded or was cancelled.

    Tests that run at the same time don't see each other's waits. ``on_wait`` is called for each one too. A
    recording inside another one takes its place until it ends.
    """
    reports: list[WaitReport] = []

    def add(report: WaitReport) -> None:
        reports.append(report)
        if on_wait is not None:
            on_wait(report)

    token = _recorder.set(add)
    try:
        yield reports
    finally:
        _recorder.reset(token)


def recorder() -> Callable[[WaitReport], object] | None:
    return _recorder.get()


def describe_error(error: BaseException) -> str:
    return f"{type(error).__name__}: {error}".removesuffix(": ")


def describe_value(value: object) -> str | None:
    """Writes a value. A value that can't be written never hides the timeout."""
    try:
        text = _describe_items(value) if isinstance(value, _LISTS) else _describe_one(value)
    except Exception:
        return None
    return text if text is None or len(text) <= _MAX_LENGTH else f"{text[:_MAX_LENGTH]}… (cut)"


_LISTS = (list, tuple, set, frozenset, deque)


def _describe_items(
    items: list[object] | tuple[object, ...] | set[object] | frozenset[object] | deque[object],
) -> str:
    count = _count(len(items), "item")
    if isinstance(items, tuple) and hasattr(items, "_fields"):
        return str(items)  # A named tuple is one thing with names.
    texts = [_describe_one(item) for item, _ in zip(items, range(_MAX_ITEMS), strict=False)]
    known = [text for text in texts if text is not None]
    if not items or len(known) < len(texts):
        return count
    return f"{count}: {', '.join(known)}{', …' if len(items) > _MAX_ITEMS else ''}"


def _describe_one(value: object) -> str | None:
    if isinstance(value, bool):
        return None
    if isinstance(value, str):
        return value or "an empty text"
    kind = type(value)
    # Without a text of its own, an object only writes its type and its address.
    has_text = kind.__str__ is not object.__str__ or kind.__repr__ is not object.__repr__
    return str(value) if has_text else None


def _count(number: int, name: str) -> str:
    return f"{number} {name}" if number == 1 else f"{number} {name}s"


def _duration(seconds: float) -> str:
    return f"{seconds * 1000:.0f} ms" if seconds < 1 else f"{f'{seconds:.1f}'.removesuffix('.0')} s"
