namespace FlooringManager.Domain.Invoices;

/// <summary>
/// Where an invoice stands. Overdue is deliberately not a stored status: it is a
/// fact about the calendar (unpaid and past its due date), so it is computed on read
/// in the company's time zone instead of needing a job to flip rows at midnight
/// (ADR-015).
/// </summary>
public enum InvoiceStatus
{
    Draft = 1,
    Sent = 2,
    PartiallyPaid = 3,
    Paid = 4,
    Void = 5
}
