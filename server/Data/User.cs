namespace GarageService.Data;

public enum UserRole
{
    Mechanic,
    Manager,
}

public class User
{
    public int Id { get; set; }
    public required string UserName { get; set; }
    public required string DisplayName { get; set; }
    public string PasswordHash { get; set; } = "";
    public UserRole Role { get; set; }
}
