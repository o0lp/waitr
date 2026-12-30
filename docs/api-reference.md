# API reference map

Each package includes XML documentation for IntelliSense. The source links
below provide the full signatures and member comments.

| API | Purpose | Declaration |
| --- | --- | --- |
| `Wait.DelayAsync` | Cancellation-aware asynchronous delay | [Wait.cs](../src/Waitr/Wait.cs) |
| `Wait.TryUntilAsync` | Poll a condition and return false on timeout | [Wait.cs](../src/Waitr/Wait.cs) |
| `Wait.UntilAsync`, `Wait.WhileAsync` | Poll a condition and throw on timeout | [Wait.cs](../src/Waitr/Wait.cs) |
| `Wait.UntilValueAsync<T>` | Poll an async value provider until its result matches | [Wait.cs](../src/Waitr/Wait.cs) |
| `Waiter` | Reusable wait settings: timeout, interval, description and ignored exceptions | [Waiter.cs](../src/Waitr/Waiter.cs) |
| `Waiter.TryUntilAsync`, `UntilAsync`, `WhileAsync`, `UntilValueAsync<T>` | Poll sync or async conditions and values with descriptive timeouts | [Waiter.cs](../src/Waitr/Waiter.cs) |
| `WaitReport.From`, `ToBugReport`, `ToString` | How a wait ended, from its `TimeoutException`, as a bug report or one line | [WaitReport.cs](../src/Waitr/Diagnostics/WaitReport.cs) |
| `WaitRecorder.Start` | Receive a `WaitReport` for each wait of the current test | [WaitRecorder.cs](../src/Waitr/Diagnostics/WaitRecorder.cs) |
| `TaskOperations.ForEachAsync<T>` | Await asynchronous actions for a collection | [TaskOperations.cs](../src/Waitr/TaskOperations.cs) |
| `SeleniumWait.Create` | Create a configurable Selenium explicit wait | [SeleniumWait.cs](../src/Waitr.Selenium/SeleniumWait.cs) |
| `SeleniumWait.UseImplicitWait` | Temporarily change a driver's implicit wait | [SeleniumWait.cs](../src/Waitr.Selenium/SeleniumWait.cs) |
| `PlaywrightWait.ForAllAsync` | Wait for a snapshot of matching elements | [PlaywrightWait.cs](../src/Waitr.Playwright/PlaywrightWait.cs) |
| `PlaywrightWait.ForPageReadyAsync` | Wait for document and supported framework readiness | [PlaywrightWait.cs](../src/Waitr.Playwright/PlaywrightWait.cs) |
