using System.Net;
using System.Text;

namespace PublicApiConsole.Tests;

// A scripted stand-in for the network. Each call to SendAsync consumes the next
// step, so a test can say "fail, fail, then succeed" and nothing leaves the machine.
public sealed class StubHttpMessageHandler : HttpMessageHandler
{
    private readonly Queue<Func<CancellationToken, Task<HttpResponseMessage>>> _steps = new();

    public int CallCount { get; private set; }
    public List<string> RequestedUrls { get; } = new();

    public StubHttpMessageHandler Respond(HttpStatusCode status, string body = "")
    {
        _steps.Enqueue(_ => Task.FromResult(new HttpResponseMessage(status)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json")
        }));
        return this;
    }

    public StubHttpMessageHandler Throw(Exception exception)
    {
        _steps.Enqueue(_ => Task.FromException<HttpResponseMessage>(exception));
        return this;
    }

    // Never answers; only ends when the caller's token is cancelled (timeout or Ctrl + C).
    public StubHttpMessageHandler Hang()
    {
        _steps.Enqueue(async token =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return new HttpResponseMessage(HttpStatusCode.OK);
        });
        return this;
    }

    // Fully custom step, e.g. to trigger a side effect at the exact moment a request starts.
    public StubHttpMessageHandler Do(Func<CancellationToken, Task<HttpResponseMessage>> step)
    {
        _steps.Enqueue(step);
        return this;
    }

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        CallCount++;
        RequestedUrls.Add(request.RequestUri!.ToString());

        if (_steps.Count == 0)
            throw new InvalidOperationException("The test did not script a response for this request.");

        return _steps.Dequeue()(cancellationToken);
    }
}
