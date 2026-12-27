namespace LogiTrack.Api.Configuration;

public class ManagerOptions
{
    public const string SectionName = "Manager";

    public string Username { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public string Password { get; set; } = string.Empty;
}
