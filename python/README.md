# Waitr for Python

Wait for a condition in a test instead of sleeping, and get a message that says what was missing when time runs out.

> **Not released yet.** Until `waitr` is on PyPI, install it from a copy of this repository with `pip install ./python`.

```python
from waitr import wait_until

order = wait_until(lambda: find_paid_order(42), timeout=30, description="order 42 to be paid")
```

`wait_until` calls the function until it returns something true, and returns that. When time runs out:

```text
waitr.WaitTimeoutError: Timed out after 30s waiting for order 42 to be paid (attempts: 148).
```

Waitr needs Python 3.11 or later and no other package. It works with every test runner.

| Function | What it does |
|---|---|
| `wait_until` | Waits for something true, and returns it |
| `wait_while` | Waits until the condition ends |
| `try_wait_until` | Returns `True` or `False` instead of raising an error |
| `wait_until_async`, `wait_while_async`, `try_wait_until_async` | The same with `await`, for asynchronous conditions |

## Good to know

- **Times** are seconds or a `timedelta`. `math.inf` waits without an end. Attempts are 0.2 seconds apart, unless you give an `interval`.
- **There is always one attempt,** also with a timeout of 0.
- **Exceptions come through at once.** Name the ones that only mean "not yet": `ignore=ConnectionError`. The last one is the cause of the timeout error.
- **A call that hangs** is interrupted when time runs out, but only in the asynchronous functions. Python can't stop an ordinary function.
- **`WaitTimeoutError`** is a `TimeoutError`, and has the number of `attempts`.
- **No secrets in a description,** because the message usually ends up in a log.

For a page in a browser, use the waits of Playwright or Selenium first. They know more about it.

## Working on it

```shell
cd python
pip install -e . --group dev
ruff format --check && ruff check && mypy && pytest
```

[`spec/`](https://github.com/o0lp/waitr/tree/main/spec) has the cases that Waitr must pass in every language. Read it before you change how a wait works.
