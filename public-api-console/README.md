# Public API Console

A C# console tool that calls the free [JSONPlaceholder](https://jsonplaceholder.typicode.com) REST API using `HttpClient` with `async`/`await`.

## How to run

```bash
cd public-api-console
dotnet run
```

Requires the .NET 8 SDK and an internet connection (option 4 works without one).

## Menu

| Option | What it does | Requirement shown |
|---|---|---|
| 1 | Get a post by ID | Basic `await client.GetAsync(...)` |
| 2 | Get a user and their posts | Two independent requests run together with `Task.WhenAll` |
| 3 | Compare sequential and parallel requests | Timing shows what async buys you |
| 4 | Simulate a network failure | DNS failure → retries → friendly error |
| 5 | Slow request (8 s) | Press **Ctrl + C** to cancel it mid-flight |

## How each requirement is met

### HttpClient with async and await
- A single `HttpClient` is created once in `Program.cs` and reused. Creating one per request wastes sockets.
- `ApiClient.GetAsync<T>()` (`Services/ApiClient.cs`) awaits `GetAsync`, `ReadAsStreamAsync` and `JsonSerializer.DeserializeAsync`. No `.Result` or `.Wait()` is called on a task that is still running.

### Handling network failures
`ApiClient` handles each kind of failure:

| Failure | How it is detected | What happens |
|---|---|---|
| No internet, DNS error, connection refused | `HttpRequestException` | Retry up to 3 times (waits 1 s, then 2 s), then show an error |
| Server is too slow | Our own timeout token fires (10 s) | Retry, then report "timed out" |
| 5xx, 408 or 429 from the server | Status code check | Retry, since these are usually temporary |
| 404 Not Found | Status code check | Fail at once, because retrying cannot help |
| Bad or unexpected JSON | `JsonException` | Fail with a readable message |

`ApiClient` wraps every failure in one `ApiException`, so the UI shows a clear message and goes back to the menu instead of crashing.

### Supporting cancellation
- Each menu action gets its own `CancellationTokenSource`. Pressing **Ctrl + C** cancels the running request and returns you to the menu. When no request is running, Ctrl + C exits as normal.
- The token is passed to every async call: `GetAsync`, `ReadAsStreamAsync`, `DeserializeAsync` and the `Task.Delay` between retries.
- The user's token and the timeout are combined with `CreateLinkedTokenSource`. That lets the code tell **"the user cancelled"** (stop now, no retry) apart from **"it timed out"** (retry):
  ```csharp
  catch (OperationCanceledException) when (userToken.IsCancellationRequested) { throw; }
  catch (OperationCanceledException) { /* timeout -> retry */ }
  ```

## Where asynchronous programming is useful

Async is worth using when code spends time **waiting on something outside the CPU** (I/O-bound work):

1. **Network calls.** An HTTP request spends almost all of its time waiting for the server to reply. With `await`, the thread is released during that wait instead of sitting idle.
2. **Several independent requests.** Option 2 fetches a user and their posts at the same time. Option 3 shows that fetching 5 posts with `Task.WhenAll` takes about as long as the slowest single request, not the sum of all five.
3. **Keeping the program responsive.** The program can still react to Ctrl + C during a slow request. In a GUI app, the window keeps redrawing. In a web server, the same threads can serve other users while one request waits on a database.
4. **File and database I/O.** Reading large files, querying databases and calling other services work the same way.
5. **Delays and retries.** `await Task.Delay(...)` waits without blocking a thread, and the wait can be cancelled.

## Where asynchronous programming is unnecessary

1. **Pure CPU work.** Sorting a list, doing calculations or formatting strings leaves nothing to wait on. Marking that code `async` only adds overhead, so helpers like `PrintMenu`, `AskForNumber` and `WriteColored` stay synchronous. For heavy CPU work, the right tool is parallelism (`Parallel.For` or `Task.Run`), not async I/O.
2. **Fast, in-memory operations.** Reading a property or a value from a `Dictionary` finishes in nanoseconds. Wrapping it in a `Task` makes it slower and harder to read.
3. **Simple one-shot scripts.** A tiny script that makes one request and exits gains little real performance from async. It is still the right habit, because `HttpClient`'s API is async-first.
4. **Steps that depend on each other.** If step B needs the result of step A, they must run one after another anyway. `await` keeps the thread free, but it cannot make the chain itself faster.
5. **Fake async.** `Task.Run(() => SomeSyncMethod())` inside a server only moves the blocking work to another thread. Nothing is gained by it.

**Rule of thumb:** use async for **waiting** (network, disk, database, timers). Use plain synchronous code for **computing**.

## Project structure

```
PublicApiConsole/
├── Program.cs              # Menu, Ctrl+C handling, the 5 demo actions
├── Models/
│   ├── Post.cs             # /posts JSON shape
│   └── User.cs             # /users JSON shape
├── Services/
│   ├── ApiClient.cs        # HttpClient wrapper: timeout, retries, cancellation, errors
│   ├── ApiException.cs     # Single error type shown to the user
│   ├── InputParser.cs      # Range-checked number parsing (no Console)
│   └── ResultFormatter.cs  # Builds the lines printed for a post / user profile (no Console)
└── tests/
    └── PublicApiConsole.Tests/   # xUnit tests, run entirely offline
```

## Testing

```bash
dotnet test tests/PublicApiConsole.Tests
```

65 tests, about a quarter of a second, no internet needed.

### What was refactored so the code could be tested

| Problem | Change |
|---|---|
| Retries slept for real (1 s, then 2 s), so a failing-request test would take seconds | `ApiClient` takes an optional `delay` function. It defaults to `Task.Delay`; tests pass one that records the wait and returns at once. |
| Retry messages were written straight to `Console`, so tests could not check them | `ApiClient` takes an optional `onRetry` callback. It defaults to the same yellow console line as before. |
| Number validation and result formatting were buried in `Program.cs` top-level code, which cannot be called from a test | Moved into `InputParser` and `ResultFormatter`. They are pure functions with no `Console` calls, and `Program.cs` now just prints what they return. |
| `MaxAttempts` was private | Made public, so tests say "after `MaxAttempts` tries" instead of repeating the number 3. |

The app behaves exactly as before: all new parameters have defaults that reproduce the old behaviour.

### How the network is faked

`ApiClient` already receives its `HttpClient` from outside, so the tests give it a `StubHttpMessageHandler` (`tests/PublicApiConsole.Tests`). A test scripts the server one reply at a time, for example "503, 503, then 200", "the host does not exist", or "never answers". Nothing leaves the machine.

### What is tested

| Area | Examples of what the tests check |
|---|---|
| Successful requests (`ApiClient`) | JSON becomes the right object; camelCase names map to PascalCase properties; extra fields are ignored; lists work; exactly one request is made to the right URL |
| Errors that must not retry | 404 and other 4xx fail at once with a readable message that includes the status code |
| Temporary errors that must retry | 500, 502, 503, 408, 429 are retried; a later success is returned; after `MaxAttempts` the error names the status code |
| Back-off | Waits are 1 s then 2 s, and there is no wait after the last attempt |
| Network failure | A transient failure recovers on retry; a permanent one gives an `ApiException` that keeps the original cause |
| Timeouts | A server that never answers is retried and then reported as "timed out" |
| Cancellation (Ctrl + C) | Cancelling mid-request, before the request, during the retry wait and during the final attempt all surface as a cancellation, never as an `ApiException`, and never trigger another attempt or a "retrying" message |
| Bad data | Malformed JSON, a wrong field type, an empty body and JSON `null` each give a clear `ApiException` and are not retried |
| `InputParser` | Both bounds are inclusive; null, blank, text, decimals, overflow and out-of-range input are rejected; a rejected number is never returned |
| `ResultFormatter` | Field order; newlines in a post body; 0, 1, 5, 6 and 100 posts (the "first 5, then ... and N more" rule); id padding |
| `ApiException` | Message and inner exception are kept |

To check that the tests can really fail, the production code was temporarily broken in five ways (5xx boundary, back-off length, treating a user cancel as a timeout, showing 6 posts, an exclusive upper bound). Every change made at least one test fail, and the code was then restored.

### What is not tested

- **`Program.cs`**: the menu loop, `Console.CancelKeyPress` wiring, colours and the five demo actions. This is thin glue that talks to the real console, and it was checked by running the app by hand instead.
- **Real network behaviour**: the live JSONPlaceholder and httpbin servers, real DNS failures and real TLS errors. The fake handler cannot show how `HttpClient` behaves against a real server. Options 3 to 5 depend on those servers.
- **The default console output** of `ApiClient` (yellow retry lines) and the real `Task.Delay` default. Tests always inject replacements, so these two defaults are only covered by running the app.
- **Timing claims**: option 3's "parallel is faster" comparison. It depends on the network, so a test for it would be unreliable.
- **Timeout tests use a 30 ms timeout and one cancel test uses 50 ms**. They are written so they cannot fail from slowness (the stub only ends when the token is cancelled), but they do rely on the .NET timer firing.
