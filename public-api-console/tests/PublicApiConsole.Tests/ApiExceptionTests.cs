using PublicApiConsole.Services;

namespace PublicApiConsole.Tests;

public class ApiExceptionTests
{
    [Fact]
    public void Constructor_MessageOnly_KeepsMessageAndHasNoInnerException()
    {
        var ex = new ApiException("boom");

        Assert.Equal("boom", ex.Message);
        Assert.Null(ex.InnerException);
    }

    [Fact]
    public void Constructor_WithInnerException_KeepsTheOriginalCause()
    {
        var cause = new HttpRequestException("socket closed");

        var ex = new ApiException("could not reach server", cause);

        Assert.Same(cause, ex.InnerException);
    }
}
