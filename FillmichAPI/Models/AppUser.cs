namespace FillmichAPI.Models;

public class AppUser
{
    public int Id { get; set; }
    public string Username { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;

    public ICollection<Package> Packages {get;}
        = new List<Package>();
}
