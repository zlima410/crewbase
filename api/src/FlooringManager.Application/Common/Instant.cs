namespace FlooringManager.Application.Common;

public static class Instant
{
    /// <summary>
    /// Normalizes a client-supplied instant to UTC. Postgres 'timestamptz' rejects a
    /// DateTimeOffset carrying a non-zero offset, and that offset is information we
    /// deliberately do not keep — the zone lives on Company, not on the row (ADR-012).
    /// </summary>
    public static DateTimeOffset? ToUtc(DateTimeOffset? value) => value?.ToUniversalTime();
}