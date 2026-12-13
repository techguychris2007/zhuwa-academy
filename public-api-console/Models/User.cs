namespace PublicApiConsole.Models;

// Shape of a user returned by https://jsonplaceholder.typicode.com/users
public class User
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Username { get; set; } = "";
    public string Email { get; set; } = "";
    public string Website { get; set; } = "";
}
