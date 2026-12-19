using System.ComponentModel.DataAnnotations;
using FlooringManager.Domain.Invoices;

namespace FlooringManager.Application.Invoices;

public sealed record InvoiceResponse(
    Guid Id,
    string InvoiceNumber,
    InvoiceStatus Status,
    Guid JobId,
    string JobNumber,
    Guid CustomerId,
    string CustomerName,
    string CustomerPhone,
    string? CustomerEmail,
    string PropertyAddress,
    decimal Amount,
    decimal AmountPaid,
    decimal BalanceDue,
    DateOnly DueDate,
    // Sent or part-paid and past due in the company's time zone. Computed, not stored.
    bool IsOverdue,
    DateTimeOffset? SentAt,
    DateOnly? PaidDate,
    string? Notes,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    IReadOnlyList<InvoiceStatus> NextStatuses);

public sealed record InvoiceListItem(
    Guid Id,
    string InvoiceNumber,
    InvoiceStatus Status,
    Guid JobId,
    string JobNumber,
    Guid CustomerId,
    string CustomerName,
    decimal Amount,
    decimal BalanceDue,
    DateOnly DueDate,
    bool IsOverdue,
    DateTimeOffset CreatedAt);

/// <summary>Company-wide totals, independent of the list's filter.</summary>
public sealed record InvoiceSummary(
    int OutstandingCount,
    decimal OutstandingBalance,
    int OverdueCount,
    decimal OverdueBalance);

public sealed record InvoiceListResponse(
    IReadOnlyList<InvoiceListItem> Items,
    int Page,
    int PageSize,
    int Total,
    InvoiceSummary Summary);

/// <summary>Narrows the list beyond a single status.</summary>
public enum InvoiceListFilter
{
    /// <summary>Sent or partially paid: money still expected.</summary>
    Outstanding = 1,
    /// <summary>Outstanding and past the due date.</summary>
    Overdue = 2
}

/// <summary>
/// Everything is optional: Amount defaults to the source estimate's total and DueDate
/// to 30 days after today in the company's time zone.
/// </summary>
public sealed record CreateInvoiceRequest(
    [Range(typeof(decimal), "0", "99999999")] decimal? Amount,
    DateOnly? DueDate,
    [MaxLength(Invoice.MaxNotesLength)] string? Notes);

/// <summary>Full replacement of the editable fields while the invoice is unsettled.</summary>
public sealed record UpdateInvoiceRequest(
    [Required][Range(typeof(decimal), "0", "99999999")] decimal? Amount,
    [Required] DateOnly? DueDate,
    [MaxLength(Invoice.MaxNotesLength)] string? Notes);

/// <summary>
/// AmountPaid is the running total received so far and is required for PartiallyPaid.
/// PaidDate applies to Paid and defaults to today in the company's time zone.
/// </summary>
public sealed record UpdateInvoiceStatusRequest(
    [Required] InvoiceStatus? Status,
    [Range(typeof(decimal), "0.01", "99999999")] decimal? AmountPaid,
    DateOnly? PaidDate) : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Status == InvoiceStatus.PartiallyPaid && AmountPaid is null)
            yield return new ValidationResult(
                "Enter how much has been paid so far.", [nameof(AmountPaid)]);
    }
}

public enum CreateInvoiceOutcome { NotFound, Created, JobNotCompleted, AlreadyInvoiced }

public sealed record CreateInvoiceResult(CreateInvoiceOutcome Outcome, InvoiceResponse? Invoice);

public enum InvoiceChangeOutcome
{
    NotFound,
    Updated,
    Unchanged,
    InvalidTransition,
    /// <summary>The invoice is Paid or Void and can no longer be edited.</summary>
    Locked,
    /// <summary>The amounts do not fit together, e.g. a part-payment of the full amount.</summary>
    InvalidAmount
}

public sealed record InvoiceChangeResult(
    InvoiceChangeOutcome Outcome,
    InvoiceResponse? Invoice,
    InvoiceStatus? From = null,
    string? Detail = null);
