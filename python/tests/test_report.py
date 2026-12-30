import asyncio
import json
import math
import re
from collections import namedtuple
from dataclasses import dataclass
from pathlib import Path

import pytest

import waitr
from waitr import WaitTimeoutError, record, try_wait_until, wait_until, wait_until_async, wait_while

CASES = json.loads((Path(__file__).parents[2] / "spec" / "reports.json").read_text("utf-8"))


@pytest.mark.parametrize("is_async", [False, True])
@pytest.mark.parametrize("case", CASES, ids=lambda case: case["name"])
def test_case(case, is_async):
    calls = 0

    def condition():
        nonlocal calls
        result = case["attempts"][min(calls, len(case["attempts"]) - 1)]
        calls += 1
        if isinstance(result, dict):
            raise LookupError(result["error"])
        return result

    options = {
        "timeout": math.inf if case["timeout"] is None else case["timeout"],
        "interval": case["interval"],
        "until": lambda value: value == case.get("until"),
        "description": case["description"],
        "ignore": LookupError if case.get("ignore") else (),
    }
    with record() as reports:
        try:
            if is_async:
                asyncio.run(wait_until_async(condition, **options))
            else:
                wait_until(condition, **options)
        except (WaitTimeoutError, LookupError):
            pass

    assert len(reports) == 1 and reports[0].attempts == calls
    assert neutral(str(reports[0])) == case["line"]
    if "report" in case:
        assert neutral(reports[0].to_bug_report()).split("\n") == case["report"]


def neutral(text):
    text = re.sub(
        r"after [\d.]+ m?s, (\d+ attempts)?", lambda m: "after {time}, " + "{n} attempts" * bool(m[1]), text
    )
    return text.replace("LookupError:", "{type}:")


def last_value(value):
    with pytest.raises(WaitTimeoutError) as caught:
        wait_until(lambda: value, 0, until=lambda _: False)
    return caught.value.report.last_value


@dataclass
class Order:
    status: str


class Plain:
    pass


class Broken:
    def __repr__(self):
        raise RuntimeError


def test_values_of_python():
    assert last_value(Order("Packed")) == "Order(status='Packed')"
    assert last_value({"status": "Packed"}) == "{'status': 'Packed'}"
    assert last_value(namedtuple("Point", "x")(1)) == "Point(x=1)"
    assert last_value(None) == "None"
    assert last_value(1.5) == "1.5"
    assert last_value([Plain()]) == "1 item"
    # These say nothing, or can't be written.
    assert [last_value(value) for value in (True, Plain(), Broken())] == [None] * 3
    assert last_value("x" * 2000) == "x" * 1000 + "… (cut)"


def test_a_recording_has_every_wait_of_its_own_test():
    seen = []
    try_wait_until(lambda: True, 1)
    with record(seen.append) as outer:
        try_wait_until(lambda: True, 1, description="one")
        with record() as inner:
            wait_while(lambda: False, 1)
        try_wait_until(lambda: False, 0, description="two")
    try_wait_until(lambda: True, 1)
    assert seen == outer
    assert [(wait.description, wait.succeeded, wait.timed_out) for wait in outer] == [
        ("one", True, False),
        ("two", False, True),
    ]
    assert [wait.description for wait in inner] == ["the condition to end"]


def test_a_cancelled_wait_is_recorded():
    async def main():
        task = asyncio.create_task(waitr.wait_until_async(lambda: False, math.inf, 0.001))
        await asyncio.sleep(0.02)
        task.cancel()
        with pytest.raises(asyncio.CancelledError):
            await task

    with record() as reports:
        asyncio.run(main())
    assert (reports[0].succeeded, reports[0].timed_out) == (False, False)
    assert reports[0].last_error == "CancelledError"


def test_an_interrupted_call_keeps_the_value_from_before():
    calls = 0

    async def condition():
        nonlocal calls
        calls += 1
        if calls > 1:
            await asyncio.sleep(60)
        return "Packed"

    with pytest.raises(WaitTimeoutError) as caught:
        asyncio.run(wait_until_async(condition, 0.1, 0.001, until=lambda value: value == "Shipped"))
    assert caught.value.report.last_value == "Packed"
