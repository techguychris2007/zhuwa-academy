using PublicApiConsole.Models;

namespace PublicApiConsole.Services;

// Turns API results into the lines the console prints. No Console calls here,
// so the output rules can be unit tested. By convention the first line is the
// headline, which Program.cs prints in green.
public static class ResultFormatter
{
    public const int MaxPostsShown = 5;

    public static IReadOnlyList<string> FormatPost(Post post) => new[]
    {
        "  REQUEST SUCCESSFUL!",
        $"  Post ID : {post.Id}",
        $"  User ID : {post.UserId}",
        $"  Title   : {post.Title}",
        $"  Body    : {post.Body.Replace("\n", " ")}"
    };

    public static IReadOnlyList<string> FormatUserProfile(User user, IReadOnlyList<Post> posts)
    {
        var lines = new List<string>
        {
            $"  {user.Name} (@{user.Username})",
            $"  Email   : {user.Email}",
            $"  Website : {user.Website}",
            $"  Posts   : {posts.Count}"
        };

        foreach (Post p in posts.Take(MaxPostsShown))
        {
            lines.Add($"    #{p.Id,-3} {p.Title}");
        }

        if (posts.Count > MaxPostsShown)
        {
            lines.Add($"    ... and {posts.Count - MaxPostsShown} more");
        }

        return lines;
    }
}
