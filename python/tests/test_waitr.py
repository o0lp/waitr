import asyncio
import json
import math
import time
from datetime import timedelta
from pathlib import Path

import pytest

from waitr import (
    WaitTimeoutError,
    try_wait_until,
    try_wait_until_async,
    wait_until,
    wait_until_async,
    wait_while,
    wait_while_async,
)

CASES = json.loads((Path(__file__).parents[2] / "spec" / "waits.json").read_text("utf-8"))


class Condition:
    """Gives the results in order. The last one repeats."""

    def __init__(self, results):
        self.results, self.attempts = results, 0

    def __call__(self):
        result = self.results[min(self.attempts, len(self.results) - 1)]
        self.attempts += 1
        if result == "throw":
            raise LookupError("not there")
        return result

    async def later(self):
        await asyncio.sleep(0)
        return self()


@pytest.mark.parametrize("kind", ["sync", "async", "async with a plain condition"])
@pytest.mark.parametrize("case", CASES, ids=lambda case: case["name"])
def test_case(case, kind):
    condition = Condition(case["results"])
    options = {"description": "the order", "ignore": LookupError if case.get("ignore") else ()}
    timeout = case.get("timeout", 30)

    def run():
        if kind == "sync":
            wait = wait_until if case["wait"] == "until" else wait_while
            return wait(condition, timeout, 0.001, **options)
        wait = wait_until_async if case["wait"] == "until" else wait_while_async
        # An asynchronous call that takes no time at all can still finish when the timeout is 0.
        target = condition.later if kind == "async" and timeout else condition
        return asyncio.run(wait(target, timeout, 0.001, **options))

    if case["outcome"] == "done":
        run()
    elif case["outcome"] == "throws":
        with pytest.raises(LookupError):
            run()
    else:
        with pytest.raises(WaitTimeoutError) as caught:
            run()
        assert (
            str(caught.value) == f"Timed out after 0s waiting for the order (attempts: {case['attempts']})."
        )
        assert caught.value.attempts == case["attempts"]
        assert isinstance(caught.value.__cause__, LookupError) == case.get("keepsException", False)
    assert condition.attempts == case["attempts"]


def test_the_value_comes_back():
    assert wait_until(Condition([None, {}, {"status": "paid"}]), 5, 0.001) == {"status": "paid"}
    assert asyncio.run(wait_until_async(Condition([0, 7]).later, 5, 0.001)) == 7


def test_the_time_is_kept():
    start = time.monotonic()
    with pytest.raises(WaitTimeoutError, match="after 0.1s"):
        wait_until(lambda: False, timedelta(milliseconds=100), 60)
    assert 0.09 < time.monotonic() - start < 2


def test_trying_returns_the_result():
    assert try_wait_until(lambda: True, 1)
    assert not try_wait_until(lambda: False, 0)
    assert asyncio.run(try_wait_until_async(Condition([False, True]).later, 5, 0.001))
    assert not asyncio.run(try_wait_until_async(lambda: False, 0))


def test_trying_does_not_hide_a_timeout_of_the_condition():
    with pytest.raises(WaitTimeoutError, match="inner"):
        try_wait_until(lambda: wait_until(lambda: False, 0, description="inner"), 5)
    with pytest.raises(TimeoutError, match="of the service"):
        asyncio.run(try_wait_until_async(service_times_out, 5))


async def service_times_out():
    raise TimeoutError("of the service")


def test_a_call_that_hangs_is_interrupted():
    async def hangs():
        await asyncio.sleep(60)

    start = time.monotonic()
    with pytest.raises(WaitTimeoutError, match=r"waiting for the service \(attempts: 1\)"):
        asyncio.run(wait_until_async(hangs, 0.05, description="the service", ignore=Exception))
    assert time.monotonic() - start < 5


def test_cancelling_comes_through():
    async def main():
        task = asyncio.create_task(wait_until_async(lambda: False, math.inf, 0.001, ignore=Exception))
        await asyncio.sleep(0.02)
        task.cancel()
        with pytest.raises(asyncio.CancelledError):
            await task

    asyncio.run(main())


@pytest.mark.filterwarnings("error")
@pytest.mark.parametrize("wait", [wait_until, wait_while, try_wait_until])
def test_an_asynchronous_condition_never_passes_by_accident(wait):
    async def condition():
        return False

    with pytest.raises(TypeError, match="_async"):
        wait(condition, 1, ignore=Exception)


@pytest.mark.parametrize("timeout, interval", [(-1, 1), (math.nan, 1), (1, 0), (1, math.inf), (1, math.nan)])
def test_impossible_times_are_refused(timeout, interval):
    with pytest.raises(ValueError):
        wait_until(lambda: True, timeout, interval)
    with pytest.raises(ValueError):
        asyncio.run(wait_until_async(lambda: True, timeout, interval))
