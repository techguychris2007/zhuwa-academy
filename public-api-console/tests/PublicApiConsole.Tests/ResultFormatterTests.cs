using PublicApiConsole.Models;
using PublicApiConsole.Services;

namespace PublicApiConsole.Tests;

public class ResultFormatterTests
{
    private static Post MakePost(int id, string title = "A title", string body = "A body", int userId = 1) =>
        new() { Id = id, UserId = userId, Title = title, Body = body };

    private static User MakeUser() => new()
    {
        Id = 1, Name = "Leanne Graham", Username = "Bret", Email = "leanne@example.org", Website = "hildegard.org"
    };

    private static List<Post> MakePosts(int count) =>
        Enumerable.Range(1, count).Select(i => MakePost(i, $"Post {i}")).ToList();

    // ---------- FormatPost ----------

    [Fact]
    public void FormatPost_ValidPost_ReturnsHeadlineThenFieldsInOrder()
    {
        var lines = ResultFormatter.FormatPost(MakePost(id: 5, title: "Hello", body: "World", userId: 2));

        Assert.Equal(new[]
        {
            "  REQUEST SUCCESSFUL!",
            "  Post ID : 5",
            "  User ID : 2",
            "  Title   : Hello",
            "  Body    : World"
        }, lines);
    }

    [Fact]
    public void FormatPost_BodyWithNewlines_PutsTheBodyOnOneLine()
    {
        var lines = ResultFormatter.FormatPost(MakePost(1, body: "line one\nline two\nline three"));

        Assert.Equal("  Body    : line one line two line three", lines[^1]);
        Assert.DoesNotContain(lines, l => l.Contains('\n'));
    }

    [Fact]
    public void FormatPost_PostWithDefaultValues_DoesNotThrow()
    {
        // Post.Title and Post.Body default to "" rather than null, which the formatter relies on.
        var lines = ResultFormatter.FormatPost(new Post());

        Assert.Equal("  Body    : ", lines[^1]);
    }

    // ---------- FormatUserProfile ----------

    [Fact]
    public void FormatUserProfile_ReturnsNameHeadlineThenContactDetailsAndPostCount()
    {
        var lines = ResultFormatter.FormatUserProfile(MakeUser(), MakePosts(2));

        Assert.Equal("  Leanne Graham (@Bret)", lines[0]);
        Assert.Equal("  Email   : leanne@example.org", lines[1]);
        Assert.Equal("  Website : hildegard.org", lines[2]);
        Assert.Equal("  Posts   : 2", lines[3]);
    }

    [Fact]
    public void FormatUserProfile_NoPosts_ShowsZeroAndListsNothing()
    {
        var lines = ResultFormatter.FormatUserProfile(MakeUser(), MakePosts(0));

        Assert.Equal("  Posts   : 0", lines[3]);
        Assert.Equal(4, lines.Count);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(5)]   // exactly the limit: everything shown, no "more" line
    public void FormatUserProfile_AtMostFivePosts_ListsEveryPostWithoutMoreLine(int count)
    {
        var lines = ResultFormatter.FormatUserProfile(MakeUser(), MakePosts(count));

        Assert.Equal(4 + count, lines.Count);
        Assert.DoesNotContain(lines, l => l.Contains("more"));
    }

    [Theory]
    [InlineData(6, 1)]
    [InlineData(10, 5)]
    [InlineData(100, 95)]
    public void FormatUserProfile_MoreThanFivePosts_ShowsFiveAndCountsTheRest(int count, int hidden)
    {
        var lines = ResultFormatter.FormatUserProfile(MakeUser(), MakePosts(count));

        Assert.Equal(4 + ResultFormatter.MaxPostsShown + 1, lines.Count);
        Assert.Equal($"    ... and {hidden} more", lines[^1]);
        Assert.Equal($"  Posts   : {count}", lines[3]);   // the header still reports the true total
    }

    [Fact]
    public void FormatUserProfile_MoreThanFivePosts_ShowsOnlyTheFirstFive()
    {
        var lines = ResultFormatter.FormatUserProfile(MakeUser(), MakePosts(8));

        Assert.Contains(lines, l => l.Contains("Post 5"));
        Assert.DoesNotContain(lines, l => l.Contains("Post 6"));
    }

    [Fact]
    public void FormatUserProfile_PostLine_PadsTheIdSoTitlesLineUp()
    {
        var lines = ResultFormatter.FormatUserProfile(MakeUser(), new List<Post> { MakePost(7, "My title") });

        Assert.Equal("    #7   My title", lines[4]);
    }
}
