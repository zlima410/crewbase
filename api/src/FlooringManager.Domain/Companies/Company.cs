namespace FlooringManager.Domain.Companies;

public sealed class Company
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string? Email { get; set; }

    /// <summary>IANA zone the company's schedule is expressed in, e.g. "America/Chicago" (ADR-012).</summary>
    public string TimeZoneId { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; }

    public ICollection<Users.User> Users { get; set; } = new List<Users.User>();
}