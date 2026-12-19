namespace FlooringManager.Application.Companies;

/// <summary>
/// The caller company's zone, as both the stored IANA identifier and a resolved
/// <see cref="TimeZoneInfo"/>.
/// </summary>
/// <remarks>
/// Both are carried because they are not interchangeable. Clients need the IANA string,
/// and <c>TimeZoneInfo.Id</c> is not guaranteed to give it back — on Windows hosts .NET
/// resolves an IANA identifier to its Windows equivalent, which ADR-012 forbids putting
/// on the wire. Server-side day-boundary math needs the <see cref="TimeZoneInfo"/>.
/// </remarks>
public sealed record CompanyTimeZone(string Id, TimeZoneInfo Zone)
{
    public static CompanyTimeZone From(string? timeZoneId)
    {
        if (string.IsNullOrWhiteSpace(timeZoneId))
            throw new InvalidTimeZoneException("The company has no TimeZoneId. Scheduling cannot be expressed without one.");

        if (!TimeZoneInfo.TryFindSystemTimeZoneById(timeZoneId, out var zone))
            throw new InvalidTimeZoneException($"'{timeZoneId}' is not a time zone this host recognizes. Expected an IANA " + "identifier such as 'America/Chicago'.");

        return new CompanyTimeZone(timeZoneId, zone);
    }
}

public interface ICompanyTimeZoneProvider
{
    Task<CompanyTimeZone> GetAsync(CancellationToken cancellationToken = default);
}