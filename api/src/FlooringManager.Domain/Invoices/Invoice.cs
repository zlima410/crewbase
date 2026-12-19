using FlooringManager.Domain.Jobs;
using FlooringManager.Domain.Shared;

namespace FlooringManager.Domain.Invoices;

/// <summary>
/// A status ledger for what a customer owes on one completed job. No money moves
/// through the app (ADR-008): the office records what happened elsewhere.
/// </summary>
public sealed class Invoice : ITenantOwned
{
    public const int MaxNotesLength = 4000;

    public Guid Id { get; set; }
    public Guid CompanyId { get; set; }
    public Guid JobId { get; set; }
    public Guid CustomerId { get; set; }

    public string InvoiceNumber { get; set; } = string.Empty;
    public InvoiceStatus Status { get; set; } = InvoiceStatus.Draft;

    public decimal Amount { get; set; }
    public decimal AmountPaid { get; set; }

    /// <summary>A calendar date in the company's time zone, not an instant (ADR-012).</summary>
    public DateOnly DueDate { get; set; }

    /// <summary>The day payment in full was received, in the company's time zone.</summary>
    public DateOnly? PaidDate { get; set; }

    public DateTimeOffset? SentAt { get; set; }

    public string? Notes { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public decimal BalanceDue => Status is InvoiceStatus.Void ? 0m : Math.Max(Amount - AmountPaid, 0m);

    /// <summary>True for money still expected (sent or part-paid) after its due date.</summary>
    public static bool IsOverdueOn(InvoiceStatus status, DateOnly dueDate, DateOnly today) =>
        status is InvoiceStatus.Sent or InvoiceStatus.PartiallyPaid && dueDate < today;

    /// <summary>
    /// Starts a draft invoice for a completed job. The caller checks the job is
    /// completed and allocates the number inside its transaction.
    /// </summary>
    public static Invoice ForJob(
        Job job, string invoiceNumber, decimal amount, DateOnly dueDate, string? notes, DateTimeOffset createdAt) =>
        new()
        {
            Id = Guid.NewGuid(),
            CompanyId = job.CompanyId,
            JobId = job.Id,
            CustomerId = job.CustomerId,
            InvoiceNumber = invoiceNumber,
            Status = InvoiceStatus.Draft,
            Amount = amount,
            AmountPaid = 0m,
            DueDate = dueDate,
            Notes = notes,
            CreatedAt = createdAt,
            UpdatedAt = createdAt
        };

    public void MarkSent(DateTimeOffset at)
    {
        Status = InvoiceStatus.Sent;
        SentAt ??= at;
        UpdatedAt = at;
    }

    public void RecordPartialPayment(decimal amountPaid, DateTimeOffset at)
    {
        Status = InvoiceStatus.PartiallyPaid;
        AmountPaid = amountPaid;
        UpdatedAt = at;
    }

    public void MarkPaid(DateOnly paidDate, DateTimeOffset at)
    {
        Status = InvoiceStatus.Paid;
        AmountPaid = Amount;
        PaidDate = paidDate;
        UpdatedAt = at;
    }

    public void MarkVoid(DateTimeOffset at)
    {
        Status = InvoiceStatus.Void;
        UpdatedAt = at;
    }
}
