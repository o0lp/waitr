"""Wait for a condition instead of sleeping, and say what was waited for when time runs out.

Times are seconds or a timedelta. math.inf waits without an end.
"""

from __future__ import annotations

import asyncio
import inspect
import math
import time
from collections.abc import Awaitable, Callable
from dataclasses import dataclass
from datetime import timedelta
from typing import Any, Generic, TypeVar, cast

__all__ = [
    "WaitTimeoutError",
    "try_wait_until",
    "try_wait_until_async",
    "wait_until",
    "wait_until_async",
    "wait_while",
    "wait_while_async",
]

T = TypeVar("T")
Seconds = float | timedelta
Ignored = type[Exception] | tuple[type[Exception], ...]


class WaitTimeoutError(TimeoutError):
    """The condition was not met in time. The cause is the ignored exception of the last attempt, if any."""

    def __init__(self, message: str, attempts: int) -> None:
        super().__init__(message)
        self.attempts = attempts


def wait_until(
    condition: Callable[[], T],
    timeout: Seconds,
    interval: Seconds = 0.2,
    *,
    description: str = "the condition",
    ignore: Ignored = (),
) -> T:
    """Call the condition until it returns something true, and return that.

    There is always at least one attempt. Keep `ignore` narrow, so that real errors show at once. Do not
    put secrets in the description, because the message usually ends up in a log.
    """
    return _poll(condition, bool, timeout, interval, ignore).value_or_error(timeout, description)


def wait_while(
    condition: Callable[[], object],
    timeout: Seconds,
    interval: Seconds = 0.2,
    *,
    description: str = "the condition to end",
    ignore: Ignored = (),
) -> None:
    """Call the condition until it returns something false."""
    _poll(condition, _false, timeout, interval, ignore).value_or_error(timeout, description)


def try_wait_until(
    condition: Callable[[], object], timeout: Seconds, interval: Seconds = 0.2, *, ignore: Ignored = ()
) -> bool:
    """Like wait_until, but return whether the condition was met. Running out of time is no error."""
    return _poll(condition, bool, timeout, interval, ignore).matched


async def wait_until_async(
    condition: Callable[[], Awaitable[T] | T],
    timeout: Seconds,
    interval: Seconds = 0.2,
    *,
    description: str = "the condition",
    ignore: Ignored = (),
) -> T:
    """Like wait_until, for an asynchronous condition. The timeout also interrupts a call that hangs."""
    result = await _poll_async(condition, bool, timeout, interval, ignore)
    return cast(T, result.value_or_error(timeout, description))


async def wait_while_async(
    condition: Callable[[], object],
    timeout: Seconds,
    interval: Seconds = 0.2,
    *,
    description: str = "the condition to end",
    ignore: Ignored = (),
) -> None:
    """Like wait_while, for an asynchronous condition."""
    result = await _poll_async(condition, _false, timeout, interval, ignore)
    result.value_or_error(timeout, description)


async def try_wait_until_async(
    condition: Callable[[], object], timeout: Seconds, interval: Seconds = 0.2, *, ignore: Ignored = ()
) -> bool:
    """Like try_wait_until, for an asynchronous condition."""
    return (await _poll_async(condition, bool, timeout, interval, ignore)).matched


@dataclass
class _Result(Generic[T]):
    matched: bool
    value: T
    attempts: int
    last_error: Exception | None

    def value_or_error(self, timeout: Seconds, description: str) -> T:
        if self.matched:
            return self.value
        message = (
            f"Timed out after {_seconds(timeout):g}s waiting for {description} (attempts: {self.attempts})."
        )
        raise WaitTimeoutError(message, self.attempts) from self.last_error


def _poll(
    condition: Callable[[], T],
    test: Callable[[T], bool],
    timeout: Seconds,
    interval: Seconds,
    ignore: Ignored,
) -> _Result[T]:
    limit, pause = _check(timeout, interval)
    deadline = time.monotonic() + limit
    attempts = 0
    value: Any = None
    while True:
        attempts += 1
        last_error = None
        try:
            value = condition()
            matched = not inspect.isawaitable(value) and test(value)
        except ignore as error:
            last_error, matched = error, False
        else:
            if inspect.isawaitable(value):
                # A coroutine counts as true, so the wait would end without having checked anything.
                if inspect.iscoroutine(value):
                    value.close()
                raise TypeError("The condition is asynchronous. Use the wait that ends in _async.")
        left = deadline - time.monotonic()
        if matched or left <= 0:
            return _Result(matched, value, attempts, last_error)
        time.sleep(min(pause, left))


async def _poll_async(
    condition: Callable[[], Any],
    test: Callable[[Any], bool],
    timeout: Seconds,
    interval: Seconds,
    ignore: Ignored,
) -> _Result[Any]:
    limit, pause = _check(timeout, interval)
    loop = asyncio.get_running_loop()
    deadline = loop.time() + limit
    attempts = 0
    last_error: Exception | None = None
    while True:
        attempts += 1
        value: Any = None
        error: Exception | None = None
        # The end of the time is an exception too, and must never count as one of the condition.
        clock = asyncio.timeout_at(None if math.isinf(limit) else deadline)
        try:
            async with clock:
                value = condition()
                if inspect.isawaitable(value):
                    value = await value
                matched = test(value)
        except Exception as raised:
            if clock.expired() and isinstance(raised, TimeoutError):
                return _Result(False, None, attempts, last_error)
            if not isinstance(raised, ignore):
                raise
            error, matched = raised, False
        last_error = error
        left = deadline - loop.time()
        if matched or left <= 0:
            return _Result(matched, value, attempts, last_error)
        await asyncio.sleep(min(pause, left))


def _false(value: object) -> bool:
    return not value


def _seconds(value: Seconds) -> float:
    return value.total_seconds() if isinstance(value, timedelta) else float(value)


def _check(timeout: Seconds, interval: Seconds) -> tuple[float, float]:
    limit, pause = _seconds(timeout), _seconds(interval)
    if not limit >= 0:  # Also refuses nan.
        raise ValueError(f"The timeout has to be 0 or more, not {limit:g}.")
    if not 0.001 <= pause < math.inf:
        raise ValueError(f"The interval has to be at least a millisecond, not {pause:g}.")
    return limit, pause
