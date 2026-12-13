using System.Diagnostics;
using PublicApiConsole.Models;
using PublicApiConsole.Services;

// ============================================================
//  PUBLIC API CONSOLE
//  Calls the free JSONPlaceholder API (https://jsonplaceholder.typicode.com)
//  using HttpClient + async/await, with failure handling and cancellation.
// ============================================================

const string BaseUrl = "https://jsonplaceholder.typicode.com";

// One HttpClient for the whole program. Creating a new one per request
// wastes sockets. Timeouts are handled per request inside ApiClient.
using var http = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
http.DefaultRequestHeaders.UserAgent.ParseAdd("PublicApiConsole/1.0");

var api = new ApiClient(http, timeout: TimeSpan.FromSeconds(10));

// The token source for the request that is running right now (null when idle).
CancellationTokenSource? currentRequest = null;

// Ctrl + C cancels the running request instead of killing the program.
// When nothing is running, Ctrl + C exits as normal.
Console.CancelKeyPress += (_, e) =>
{
    CancellationTokenSource? cts = currentRequest;
    if (cts != null)
    {
        e.Cancel = true;
        cts.Cancel();
        Console.WriteLine("\n  Cancellation requested...");
    }
};

PrintBanner();

while (true)
{
    PrintMenu();
    Console.Write("Choose an option: ");
    string? choice = Console.ReadLine()?.Trim();

    if (choice is null or "0")
    {
        Console.WriteLine("Goodbye!");
        break;
    }

    switch (choice)
    {
        case "1":
            int postId = AskForNumber("Post ID (1-100): ", 1, 100);
            await RunAsync(token => ShowPostAsync(postId, token));
            break;
        case "2":
            int userId = AskForNumber("User ID (1-10): ", 1, 10);
            await RunAsync(token => ShowUserProfileAsync(userId, token));
            break;
        case "3":
            await RunAsync(CompareSequentialAndParallelAsync);
            break;
        case "4":
            await RunAsync(SimulateNetworkFailureAsync);
            break;
        case "5":
            await RunAsync(SimulateSlowRequestAsync);
            break;
        default:
            Console.WriteLine("Unknown option, try again.");
            break;
    }
}

// ------------------------------------------------------------
//  Runs one menu action with its own cancellation token and
//  turns every kind of failure into a readable message.
// ------------------------------------------------------------
async Task RunAsync(Func<CancellationToken, Task> action)
{
    using var cts = new CancellationTokenSource();
    currentRequest = cts;
    Console.WriteLine("  (Press Ctrl + C to cancel)\n");

    try
    {
        await action(cts.Token);
    }
    catch (OperationCanceledException)
    {
        WriteColored("  The request was cancelled by the user.", ConsoleColor.Yellow);
    }
    catch (ApiException ex)
    {
        WriteColored($"  Error: {ex.Message}", ConsoleColor.Red);
    }
    finally
    {
        currentRequest = null;
    }
}

// Option 1: a single request.
async Task ShowPostAsync(int id, CancellationToken token)
{
    Post post = await api.GetAsync<Post>($"{BaseUrl}/posts/{id}", token);

    WriteColored("  REQUEST SUCCESSFUL!", ConsoleColor.Green);
    Console.WriteLine($"  Post ID : {post.Id}");
    Console.WriteLine($"  User ID : {post.UserId}");
    Console.WriteLine($"  Title   : {post.Title}");
    Console.WriteLine($"  Body    : {post.Body.Replace("\n", " ")}");
}

// Option 2: two independent requests started at the same time.
async Task ShowUserProfileAsync(int id, CancellationToken token)
{
    // Start both downloads, THEN wait. They run at the same time
    // because neither one needs the result of the other.
    Task<User> userTask = api.GetAsync<User>($"{BaseUrl}/users/{id}", token);
    Task<List<Post>> postsTask = api.GetAsync<List<Post>>($"{BaseUrl}/posts?userId={id}", token);

    await Task.WhenAll(userTask, postsTask);

    User user = userTask.Result;          // safe: the task has already finished
    List<Post> posts = postsTask.Result;

    WriteColored($"  {user.Name} (@{user.Username})", ConsoleColor.Green);
    Console.WriteLine($"  Email   : {user.Email}");
    Console.WriteLine($"  Website : {user.Website}");
    Console.WriteLine($"  Posts   : {posts.Count}");
    foreach (Post p in posts.Take(5))
    {
        Console.WriteLine($"    #{p.Id,-3} {p.Title}");
    }
    if (posts.Count > 5)
    {
        Console.WriteLine($"    ... and {posts.Count - 5} more");
    }
}

// Option 3: shows WHY async helps when there are many I/O calls.
async Task CompareSequentialAndParallelAsync(CancellationToken token)
{
    int[] ids = { 1, 2, 3, 4, 5 };

    var timer = Stopwatch.StartNew();
    foreach (int id in ids)
    {
        // Waits for each request before starting the next one.
        await api.GetAsync<Post>($"{BaseUrl}/posts/{id}", token);
    }
    long sequentialMs = timer.ElapsedMilliseconds;

    timer.Restart();
    // Starts all five requests, then waits for them together.
    Post[] posts = await Task.WhenAll(
        ids.Select(id => api.GetAsync<Post>($"{BaseUrl}/posts/{id}", token)));
    long parallelMs = timer.ElapsedMilliseconds;

    Console.WriteLine($"  Fetched {posts.Length} posts.");
    Console.WriteLine($"  One after another : {sequentialMs,5} ms");
    Console.WriteLine($"  All at once       : {parallelMs,5} ms");
    WriteColored("  While waiting on the network, no thread was blocked in either case.", ConsoleColor.Cyan);
}

// Option 4: a host that does not exist -> HttpRequestException -> retries -> friendly error.
async Task SimulateNetworkFailureAsync(CancellationToken token)
{
    Console.WriteLine("  Calling a server that does not exist...");
    await api.GetAsync<Post>("https://this-host-does-not-exist.invalid/posts/1", token);
}

// Option 5: a slow endpoint so there is time to press Ctrl + C.
async Task SimulateSlowRequestAsync(CancellationToken token)
{
    Console.WriteLine("  Calling an endpoint that takes ~8 seconds to answer.");
    Console.WriteLine("  Press Ctrl + C now to see cancellation work.");
    // httpbin's /delay/n waits n seconds before replying.
    await api.GetAsync<Dictionary<string, object>>("https://httpbin.org/delay/8", token);
    WriteColored("  The slow request finished (you did not cancel it).", ConsoleColor.Green);
}

// ------------------------------------------------------------
//  Console helpers (plain synchronous code: nothing to wait on)
// ------------------------------------------------------------
static void PrintBanner()
{
    Console.WriteLine("================================");
    Console.WriteLine("       PUBLIC API CONSOLE");
    Console.WriteLine("================================");
    Console.WriteLine("Data source: jsonplaceholder.typicode.com");
}

static void PrintMenu()
{
    Console.WriteLine();
    Console.WriteLine("1. Get a post by ID");
    Console.WriteLine("2. Get a user and their posts (2 requests in parallel)");
    Console.WriteLine("3. Compare sequential vs parallel requests");
    Console.WriteLine("4. Simulate a network failure");
    Console.WriteLine("5. Slow request (try cancelling with Ctrl + C)");
    Console.WriteLine("0. Exit");
}

static int AskForNumber(string prompt, int min, int max)
{
    while (true)
    {
        Console.Write(prompt);
        string? input = Console.ReadLine();
        if (input is null)
        {
            Environment.Exit(0); // input stream closed
        }
        if (int.TryParse(input, out int value) && value >= min && value <= max)
        {
            return value;
        }
        Console.WriteLine($"  Please enter a whole number from {min} to {max}.");
    }
}

static void WriteColored(string text, ConsoleColor color)
{
    Console.ForegroundColor = color;
    Console.WriteLine(text);
    Console.ResetColor();
}
