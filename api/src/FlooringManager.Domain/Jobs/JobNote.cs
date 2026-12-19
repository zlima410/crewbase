using FlooringManager.Domain.Shared;

namespace FlooringManager.Domain.Jobs;

/// <summary>
/// A timestamped field note on a job. Append-only: there is deliberately no way to
/// edit or delete one, so the job's history cannot be rewritten after the fact.
/// </summary>
public sealed class JobNote : ITenantOwned
{
    public const int MaxTextLength = 2000;

    public Guid Id { get; set; }
    public Guid CompanyId { get; set; }
    public Guid JobId { get; set; }
    public Guid AuthorUserId { get; set; }
    public string Text { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }
}
