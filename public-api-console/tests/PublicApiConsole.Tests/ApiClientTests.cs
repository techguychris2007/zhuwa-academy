using System.Net;
using PublicApiConsole.Models;
using PublicApiConsole.Services;

namespace PublicApiConsole.Tests;

// Every test runs against a scripted fake network (StubHttpMessageHandler).
// Retry waits are recorded instead of slept, so the whole class runs in well under a second.
public class ApiClientTests : IDisposable
{
    private const string Url = "https://api.test/posts/1";
    private const string PostJson = """{"userId":1,"id":1,"title":"hello","body":"world"}""";

    private readonly StubHttpMessageHandler _handler = new();
    private readonly HttpClient _http;
    private readonly List<TimeSpan> _delays = new();
    private readonly List<string> _retryMessages = new();

    public ApiClientTests()
    {
        _http = new HttpClient(_handler) { Timeout = Timeout.InfiniteTimeSpan };
    }

    public void Dispose() => _http.Dispose();

    private ApiClient CreateClient(TimeSpan? timeout = null, Func<TimeSpan, CancellationToken, Task>? delay = null) =>
        new(_http, timeout ?? TimeSpan.FromSeconds(30), delay ?? RecordDelay, _retryMessages.Add);

    private Task RecordDelay(TimeSpan delay, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        _delays.Add(delay);
        return Task.CompletedTask;
    }

    // ---------- Successful responses ----------

    [Fact]
    public async Task GetAsync_ValidJson_ReturnsDeserializedObject()
    {
        _handler.Respond(HttpStatusCode.OK, PostJson);

        Post post = await CreateClient().GetAsync<Post>(Url, CancellationToken.None);

        Assert.Equal(1, post.Id);
        Assert.Equal("hello", post.Title);
        Assert.Equal("world", post.Body);
    }

    [Fact]
    public async Task GetAsync_JsonWithCamelCaseNames_FillsPascalCaseProperties()
    {
        _handler.Respond(HttpStatusCode.OK, """{"userId":42,"id":7,"title":"t","body":"b"}""");

        Post post = await CreateClient().GetAsync<Post>(Url, CancellationToken.None);

        Assert.Equal(42, post.UserId);
        Assert.Equal(7, post.Id);
    }

    [Fact]
    public async Task GetAsync_JsonArray_ReturnsList()
    {
        _handler.Respond(HttpStatusCode.OK, "[" + PostJson + "," + PostJson + "]");

        List<Post> posts = await CreateClient().GetAsync<List<Post>>(Url, CancellationToken.None);

        Assert.Equal(2, posts.Count);
    }

    [Fact]
    public async Task GetAsync_UserJsonWithExtraFields_IgnoresFieldsTheModelDoesNotHave()
    {
        // The real /users endpoint also sends address, phone, company, ...
        _handler.Respond(HttpStatusCode.OK, """
            {"id":1,"name":"Leanne Graham","username":"Bret","email":"l@x.org","website":"hildegard.org",
             "phone":"1-770-736-8031","address":{"street":"Kulas Light","geo":{"lat":"-37.3159"}},
             "company":{"name":"Romaguera-Crona"}}
            """);

        User user = await CreateClient().GetAsync<User>("https://api.test/users/1", CancellationToken.None);

        Assert.Equal("Leanne Graham", user.Name);
        Assert.Equal("Bret", user.Username);
    }

    [Fact]
    public async Task GetAsync_Success_MakesExactlyOneRequestToTheGivenUrlWithoutWaiting()
    {
        _handler.Respond(HttpStatusCode.OK, PostJson);

        await CreateClient().GetAsync<Post>(Url, CancellationToken.None);

        Assert.Equal(1, _handler.CallCount);
        Assert.Equal(Url, _handler.RequestedUrls.Single());
        Assert.Empty(_delays);
        Assert.Empty(_retryMessages);
    }

    // ---------- Errors that must NOT be retried ----------

    [Fact]
    public async Task GetAsync_NotFound_ThrowsApiExceptionNamingTheUrl()
    {
        _handler.Respond(HttpStatusCode.NotFound);

        var ex = await Assert.ThrowsAsync<ApiException>(
            () => CreateClient().GetAsync<Post>(Url, CancellationToken.None));

        Assert.Contains("404", ex.Message);
        Assert.Contains(Url, ex.Message);
    }

    [Fact]
    public async Task GetAsync_NotFound_DoesNotRetry()
    {
        _handler.Respond(HttpStatusCode.NotFound);

        await Assert.ThrowsAsync<ApiException>(
            () => CreateClient().GetAsync<Post>(Url, CancellationToken.None));

        Assert.Equal(1, _handler.CallCount);
        Assert.Empty(_delays);
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest, "400")]
    [InlineData(HttpStatusCode.Unauthorized, "401")]
    [InlineData(HttpStatusCode.Forbidden, "403")]
    public async Task GetAsync_ClientError_ThrowsApiExceptionWithStatusCodeAndDoesNotRetry(
        HttpStatusCode status, string expectedCode)
    {
        _handler.Respond(status);

        var ex = await Assert.ThrowsAsync<ApiException>(
            () => CreateClient().GetAsync<Post>(Url, CancellationToken.None));

        Assert.Contains(expectedCode, ex.Message);
        Assert.Equal(1, _handler.CallCount);
    }

    // ---------- Temporary server errors: retry ----------

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.BadGateway)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    [InlineData(HttpStatusCode.RequestTimeout)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    public async Task GetAsync_TemporaryStatusThenSuccess_RetriesAndReturnsResult(HttpStatusCode temporary)
    {
        _handler.Respond(temporary).Respond(HttpStatusCode.OK, PostJson);

        Post post = await CreateClient().GetAsync<Post>(Url, CancellationToken.None);

        Assert.Equal(1, post.Id);
        Assert.Equal(2, _handler.CallCount);
        Assert.Contains(((int)temporary).ToString(), Assert.Single(_retryMessages));
    }

    [Fact]
    public async Task GetAsync_ServerErrorOnEveryAttempt_GivesUpAfterMaxAttemptsWithStatusInMessage()
    {
        for (int i = 0; i < ApiClient.MaxAttempts; i++)
            _handler.Respond(HttpStatusCode.ServiceUnavailable);

        var ex = await Assert.ThrowsAsync<ApiException>(
            () => CreateClient().GetAsync<Post>(Url, CancellationToken.None));

        Assert.Contains("503", ex.Message);
        Assert.Equal(ApiClient.MaxAttempts, _handler.CallCount);
    }

    [Fact]
    public async Task GetAsync_RepeatedFailures_WaitsOneSecondThenTwoAndNeverAfterTheLastAttempt()
    {
        for (int i = 0; i < ApiClient.MaxAttempts; i++)
            _handler.Respond(HttpStatusCode.InternalServerError);

        await Assert.ThrowsAsync<ApiException>(
            () => CreateClient().GetAsync<Post>(Url, CancellationToken.None));

        Assert.Equal(new[] { TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2) }, _delays);
    }

    [Fact]
    public async Task GetAsync_Retry_ReportsAttemptNumberReasonAndDelay()
    {
        _handler.Respond(HttpStatusCode.ServiceUnavailable).Respond(HttpStatusCode.OK, PostJson);

        await CreateClient().GetAsync<Post>(Url, CancellationToken.None);

        string message = Assert.Single(_retryMessages);
        Assert.Contains("Attempt 1", message);
        Assert.Contains("503", message);
        Assert.Contains("1s", message);
    }

    // ---------- Network failures ----------

    [Fact]
    public async Task GetAsync_NetworkErrorThenSuccess_RecoversOnRetry()
    {
        _handler.Throw(new HttpRequestException("No such host is known"))
                .Respond(HttpStatusCode.OK, PostJson);

        Post post = await CreateClient().GetAsync<Post>(Url, CancellationToken.None);

        Assert.Equal("hello", post.Title);
        Assert.Equal(2, _handler.CallCount);
    }

    [Fact]
    public async Task GetAsync_NetworkAlwaysDown_ThrowsApiExceptionKeepingTheOriginalCause()
    {
        for (int i = 0; i < ApiClient.MaxAttempts; i++)
            _handler.Throw(new HttpRequestException("No such host is known"));

        var ex = await Assert.ThrowsAsync<ApiException>(
            () => CreateClient().GetAsync<Post>(Url, CancellationToken.None));

        Assert.Contains($"{ApiClient.MaxAttempts} attempts", ex.Message);
        Assert.Contains("No such host is known", ex.Message);
        Assert.IsType<HttpRequestException>(ex.InnerException);
        Assert.Equal(ApiClient.MaxAttempts, _handler.CallCount);
    }

    // ---------- Timeouts ----------

    [Fact]
    public async Task GetAsync_ServerNeverAnswers_ThrowsTimeoutApiExceptionAfterMaxAttempts()
    {
        for (int i = 0; i < ApiClient.MaxAttempts; i++)
            _handler.Hang();

        var ex = await Assert.ThrowsAsync<ApiException>(
            () => CreateClient(timeout: TimeSpan.FromMilliseconds(30)).GetAsync<Post>(Url, CancellationToken.None));

        Assert.Contains("timed out", ex.Message);
        Assert.Equal(ApiClient.MaxAttempts, _handler.CallCount);
    }

    [Fact]
    public async Task GetAsync_TimeoutThenSuccess_RetriesAndReturnsResult()
    {
        _handler.Hang().Respond(HttpStatusCode.OK, PostJson);

        Post post = await CreateClient(timeout: TimeSpan.FromMilliseconds(30))
            .GetAsync<Post>(Url, CancellationToken.None);

        Assert.Equal(1, post.Id);
        Assert.Equal(2, _handler.CallCount);
    }

    // ---------- User cancellation (Ctrl + C) ----------

    [Fact]
    public async Task GetAsync_UserCancelsDuringRequest_ThrowsCancellationNotApiExceptionAndDoesNotRetry()
    {
        _handler.Hang();
        using var cts = new CancellationTokenSource();
        cts.CancelAfter(TimeSpan.FromMilliseconds(50));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => CreateClient().GetAsync<Post>(Url, cts.Token));

        Assert.Equal(1, _handler.CallCount);
        Assert.Empty(_delays);
        Assert.Empty(_retryMessages);   // a user cancel must not be reported as "timed out, retrying"
    }

    [Fact]
    public async Task GetAsync_UserCancelsDuringFinalAttempt_ThrowsCancellationNotTimeoutApiException()
    {
        using var cts = new CancellationTokenSource();
        _handler.Respond(HttpStatusCode.ServiceUnavailable)
                .Respond(HttpStatusCode.ServiceUnavailable)
                .Do(async token =>
                {
                    cts.Cancel();   // Ctrl + C lands while the third and last attempt is in flight
                    await Task.Delay(Timeout.Infinite, token);
                    return new HttpResponseMessage(HttpStatusCode.OK);
                });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => CreateClient().GetAsync<Post>(Url, cts.Token));

        Assert.Equal(ApiClient.MaxAttempts, _handler.CallCount);
    }

    [Fact]
    public async Task GetAsync_TokenAlreadyCancelled_ThrowsOperationCanceled()
    {
        _handler.Hang();
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => CreateClient().GetAsync<Post>(Url, cts.Token));
    }

    [Fact]
    public async Task GetAsync_UserCancelsWhileWaitingToRetry_StopsWithoutAnotherAttempt()
    {
        _handler.Respond(HttpStatusCode.ServiceUnavailable).Respond(HttpStatusCode.OK, PostJson);
        using var cts = new CancellationTokenSource();

        // Simulates Ctrl + C arriving during the back-off wait.
        Task CancelDuringWait(TimeSpan delay, CancellationToken token)
        {
            cts.Cancel();
            token.ThrowIfCancellationRequested();
            return Task.CompletedTask;
        }

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => CreateClient(delay: CancelDuringWait).GetAsync<Post>(Url, cts.Token));

        Assert.Equal(1, _handler.CallCount);
    }

    // ---------- Bad payloads ----------

    [Theory]
    [InlineData("this is not json")]
    [InlineData("""{"id":""")]
    [InlineData("")]
    public async Task GetAsync_MalformedJson_ThrowsApiExceptionAndDoesNotRetry(string body)
    {
        _handler.Respond(HttpStatusCode.OK, body);

        var ex = await Assert.ThrowsAsync<ApiException>(
            () => CreateClient().GetAsync<Post>(Url, CancellationToken.None));

        Assert.Contains("format", ex.Message);
        Assert.IsAssignableFrom<System.Text.Json.JsonException>(ex.InnerException);
        Assert.Equal(1, _handler.CallCount);
    }

    [Fact]
    public async Task GetAsync_FieldHasWrongType_ThrowsApiException()
    {
        _handler.Respond(HttpStatusCode.OK, """{"id":"not-a-number","title":"t"}""");

        await Assert.ThrowsAsync<ApiException>(
            () => CreateClient().GetAsync<Post>(Url, CancellationToken.None));
    }

    [Fact]
    public async Task GetAsync_JsonNull_ThrowsEmptyResponseApiException()
    {
        _handler.Respond(HttpStatusCode.OK, "null");

        var ex = await Assert.ThrowsAsync<ApiException>(
            () => CreateClient().GetAsync<Post>(Url, CancellationToken.None));

        Assert.Contains("empty response", ex.Message);
    }
}
