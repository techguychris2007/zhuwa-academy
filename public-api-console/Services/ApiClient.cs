using System.Net;
using System.Text.Json;

namespace PublicApiConsole.Services;

// Wraps HttpClient and adds the things a real tool needs:
//   - a per-request timeout
//   - retries for temporary network problems
//   - cancellation (Ctrl + C) that stops the request straight away
//   - friendly error messages instead of raw exceptions
public class ApiClient
{
    private const int MaxAttempts = 3;

    // The API sends "userId", our C# property is "UserId" -> ignore case.
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly HttpClient _http;
    private readonly TimeSpan _timeout;

    public ApiClient(HttpClient http, TimeSpan timeout)
    {
        _http = http;
        _timeout = timeout;
    }

    // Download JSON from a URL and turn it into a C# object.
    // userToken is cancelled when the user presses Ctrl + C.
    public async Task<T> GetAsync<T>(string url, CancellationToken userToken)
    {
        for (int attempt = 1; ; attempt++)
        {
            // Combine the user's token with our own timeout token.
            // Whichever fires first cancels the request.
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(userToken);
            timeoutCts.CancelAfter(_timeout);

            try
            {
                using HttpResponseMessage response = await _http.GetAsync(url, timeoutCts.Token);

                if (response.StatusCode == HttpStatusCode.NotFound)
                {
                    // Not a network failure: retrying will not help.
                    throw new ApiException($"Nothing was found at {url} (404).");
                }

                if (IsTemporaryError(response.StatusCode) && attempt < MaxAttempts)
                {
                    await WaitBeforeRetryAsync(attempt, $"server answered {(int)response.StatusCode}", userToken);
                    continue;
                }

                if (!response.IsSuccessStatusCode)
                {
                    throw new ApiException(
                        $"The server answered with {(int)response.StatusCode} {response.ReasonPhrase}.");
                }

                await using Stream body = await response.Content.ReadAsStreamAsync(timeoutCts.Token);
                T? result = await JsonSerializer.DeserializeAsync<T>(body, JsonOptions, timeoutCts.Token);

                return result ?? throw new ApiException("The API returned an empty response.");
            }
            catch (OperationCanceledException) when (userToken.IsCancellationRequested)
            {
                // The user pressed Ctrl + C: do NOT retry, pass it up.
                throw;
            }
            catch (OperationCanceledException ex)
            {
                // Our timeout fired, not the user.
                if (attempt < MaxAttempts)
                {
                    await WaitBeforeRetryAsync(attempt, "request timed out", userToken);
                    continue;
                }
                throw new ApiException(
                    $"The request timed out after {_timeout.TotalSeconds:0} seconds ({MaxAttempts} attempts).", ex);
            }
            catch (HttpRequestException ex)
            {
                // No internet, DNS failure, connection refused, SSL problem...
                if (attempt < MaxAttempts)
                {
                    await WaitBeforeRetryAsync(attempt, ex.Message, userToken);
                    continue;
                }
                throw new ApiException(
                    $"Could not reach the server after {MaxAttempts} attempts: {ex.Message}", ex);
            }
            catch (JsonException ex)
            {
                throw new ApiException("The API sent data in a format this tool does not understand.", ex);
            }
        }
    }

    private static bool IsTemporaryError(HttpStatusCode code) =>
        code == HttpStatusCode.RequestTimeout ||        // 408
        code == HttpStatusCode.TooManyRequests ||       // 429
        (int)code >= 500;                               // 5xx server errors

    // Back off 1s, 2s, 4s... Task.Delay is cancellable, so Ctrl + C
    // also interrupts the wait between retries.
    private static async Task WaitBeforeRetryAsync(int attempt, string reason, CancellationToken token)
    {
        TimeSpan delay = TimeSpan.FromSeconds(Math.Pow(2, attempt - 1));
        Console.ForegroundColor = ConsoleColor.Yellow;
        Console.WriteLine($"  Attempt {attempt} failed ({reason}). Retrying in {delay.TotalSeconds:0}s...");
        Console.ResetColor();
        await Task.Delay(delay, token);
    }
}
