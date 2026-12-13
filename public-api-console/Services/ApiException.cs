namespace PublicApiConsole.Services;

// One exception type the UI can catch for every "the API call failed" case
// (no internet, DNS failure, timeout, bad status code, bad JSON).
public class ApiException : Exception
{
    public ApiException(string message, Exception? inner = null)
        : base(message, inner)
    {
    }
}
