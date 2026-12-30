"""Wait for a condition instead of sleeping, and say what was waited for when time runs out.

Times are seconds or a timedelta. math.inf waits without an end.
"""

from __future__ import annotations

import asyncio
import inspect
import math
import time
from collections.abc import Awaitable, Callable
from datetime import timedelta
from typing import Any, TypeVar, cast

from ._report import WaitReport, describe_error, describe_value, record, recorder

__all__ = [
    "WaitReport",
    "WaitTimeoutError",
    "record",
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

    def __init__(self, message: str, report: WaitReport) -> None:
        super().__init__(message)
        self.report = report
        """What the wait saw. Its to_bug_report() can be pasted into a bug tracker."""

    @property
    def attempts(self) -> int:
        return self.report.attempts


def wait_until(
    condition: Callable[[], T],
    timeout: Seconds,
    interval: Seconds = 0.2,
    *,
    until: Callable[[T], object] = bool,
    description: str = "the condition",
    ignore: Ignored = (),
) -> T:
    """Call the condition until it returns something true, and return that.

    With `until`, wait for a value that passes it. The bug report of a timeout then shows the last value.
    There is always at least one attempt. Keep `ignore` narrow, so that real errors show at once. Do not
    put secrets in the description, because the message usually ends up in a log.
    """
    wait = _Wait(timeout, interval, description, ignore)
    _poll(wait, condition, until)
    return cast(T, wait.value_or_error())


def wait_while(
    condition: Callable[[], object],
    timeout: Seconds,
    interval: Seconds = 0.2,
    *,
    description: str = "the condition to end",
    ignore: Ignored = (),
) -> None:
    """Call the condition until it returns something false."""
    wait = _Wait(timeout, interval, description, ignore)
    _poll(wait, condition, _false)
    wait.value_or_error()


def try_wait_until(
    condition: Callable[[], object],
    timeout: Seconds,
    interval: Seconds = 0.2,
    *,
    description: str = "the condition",
    ignore: Ignored = (),
) -> bool:
    """Like wait_until, but return whether the condition was met. Running out of time is no error."""
    wait = _Wait(timeout, interval, description, ignore)
    _poll(wait, condition, bool)
    return wait.matched


async def wait_until_async(
    condition: Callable[[], Awaitable[T] | T],
    timeout: Seconds,
    interval: Seconds = 0.2,
    *,
    until: Callable[[T], object] = bool,
    description: str = "the condition",
    ignore: Ignored = (),
) -> T:
    """Like wait_until, for an asynchronous condition. The timeout also interrupts a call that hangs."""
    wait = _Wait(timeout, interval, description, ignore)
    await _poll_async(wait, condition, until)
    return cast(T, wait.value_or_error())


async def wait_while_async(
    condition: Callable[[], object],
    timeout: Seconds,
    interval: Seconds = 0.2,
    *,
    description: str = "the condition to end",
    ignore: Ignored = (),
) -> None:
    """Like wait_while, for an asynchronous condition."""
    wait = _Wait(timeout, interval, description, ignore)
    await _poll_async(wait, condition, _false)
    wait.value_or_error()


async def try_wait_until_async(
    condition: Callable[[], object],
    timeout: Seconds,
    interval: Seconds = 0.2,
    *,
    description: str = "the condition",
    ignore: Ignored = (),
) -> bool:
    """Like try_wait_until, for an asynchronous condition."""
    wait = _Wait(timeout, interval, description, ignore)
    await _poll_async(wait, condition, bool)
    return wait.matched


class _Wait:
    """One wait, and what it has seen so far."""

    def __init__(self, timeout: Seconds, interval: Seconds, description: str, ignore: Ignored) -> None:
        self.timeout, self.interval = _seconds(timeout), _seconds(interval)
        if not self.timeout >= 0:  # Also refuses nan.
            raise ValueError(f"The timeout has to be 0 or more, not {self.timeout:g}.")
        if not 0.001 <= self.interval < math.inf:
            raise ValueError(f"The interval has to be at least a millisecond, not {self.interval:g}.")
        self.description = description.strip() or "the condition"
        self.ignore = ignore
        self.start = time.monotonic()
        self.attempts = 0
        self.matched = False
        self.value: Any = None
        self.has_value = False
        self.last_error: Exception | None = None

    @property
    def left(self) -> float:
        return self.start + self.timeout - time.monotonic()

    def saw(self, value: Any, matched: object) -> None:
        self.value, self.has_value, self.matched, self.last_error = value, True, bool(matched), None

    def report(self, error: BaseException | None = None) -> WaitReport:
        last_error = error or self.last_error
        return WaitReport(
            description=self.description,
            timeout=self.timeout,
            interval=self.interval,
            elapsed=time.monotonic() - self.start,
            attempts=self.attempts,
            succeeded=self.matched,
            timed_out=not self.matched and error is None,
            last_value=describe_value(self.value) if self.has_value and not self.matched else None,
            last_error=None if last_error is None else describe_error(last_error),
        )

    def __enter__(self) -> _Wait:
        return self

    def __exit__(self, _: object, error: BaseException | None, __: object) -> None:
        if on_wait := recorder():
            on_wait(self.report(error))

    def value_or_error(self) -> Any:
        if self.matched:
            return self.value
        message = (
            f"Timed out after {self.timeout:g}s waiting for {self.description} (attempts: {self.attempts})."
        )
        raise WaitTimeoutError(message, self.report()) from self.last_error


def _poll(wait: _Wait, condition: Callable[[], Any], test: Callable[[Any], object]) -> None:
    with wait:
        while True:
            wait.attempts += 1
            try:
                value = condition()
                if not inspect.isawaitable(value):
                    wait.saw(value, test(value))
            except wait.ignore as error:
                wait.last_error = error
            else:
                if inspect.isawaitable(value):
                    # A coroutine counts as true, so the wait would end without having checked anything.
                    if inspect.iscoroutine(value):
                        value.close()
                    raise TypeError("The condition is asynchronous. Use the wait that ends in _async.")
            left = wait.left
            if wait.matched or left <= 0:
                return
            time.sleep(min(wait.interval, left))


async def _poll_async(wait: _Wait, condition: Callable[[], Any], test: Callable[[Any], object]) -> None:
    loop = asyncio.get_running_loop()
    with wait:
        while True:
            wait.attempts += 1
            # The end of the time is an exception too, and must never count as one of the condition.
            clock = asyncio.timeout_at(None if math.isinf(wait.timeout) else loop.time() + wait.left)
            try:
                async with clock:
                    value = condition()
                    if inspect.isawaitable(value):
                        value = await value
                    wait.saw(value, test(value))
            except Exception as error:
                if clock.expired() and isinstance(error, TimeoutError):
                    wait.matched = False
                    return
                if not isinstance(error, wait.ignore):
                    raise
                wait.last_error = error
            left = wait.left
            if wait.matched or left <= 0:
                return
            await asyncio.sleep(min(wait.interval, left))


def _false(value: object) -> bool:
    return not value


def _seconds(value: Seconds) -> float:
    return value.total_seconds() if isinstance(value, timedelta) else float(value)
