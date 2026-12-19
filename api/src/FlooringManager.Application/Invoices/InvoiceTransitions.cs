using FlooringManager.Domain.Invoices;

namespace FlooringManager.Application.Invoices;

/// <summary>The invoice status workflow (ADR-015).</summary>
/// <remarks>
/// <code>
/// Draft         → Sent | PartiallyPaid | Paid | Void
/// Sent          → PartiallyPaid | Paid | Void
/// PartiallyPaid → PartiallyPaid (another payment) | Paid | Void
/// Paid, Void: final
/// </code>
/// A Draft may jump straight to paid because crews are often paid on the spot, before
/// any invoice was sent. Nothing moves back to Draft or Sent: a mistake is voided.
/// </remarks>
public static class InvoiceTransitions
{
    private static readonly IReadOnlyDictionary<InvoiceStatus, InvoiceStatus[]> Allowed =
        new Dictionary<InvoiceStatus, InvoiceStatus[]>
        {
            [InvoiceStatus.Draft] = [InvoiceStatus.Sent, InvoiceStatus.PartiallyPaid, InvoiceStatus.Paid, InvoiceStatus.Void],
            [InvoiceStatus.Sent] = [InvoiceStatus.PartiallyPaid, InvoiceStatus.Paid, InvoiceStatus.Void],
            [InvoiceStatus.PartiallyPaid] = [InvoiceStatus.PartiallyPaid, InvoiceStatus.Paid, InvoiceStatus.Void],
            [InvoiceStatus.Paid] = [],
            [InvoiceStatus.Void] = []
        };

    public static IReadOnlyList<InvoiceStatus> From(InvoiceStatus status) =>
        Allowed.TryGetValue(status, out var next) ? next : [];

    public static bool CanMove(InvoiceStatus from, InvoiceStatus to) => From(from).Contains(to);

    /// <summary>Amount, due date and notes stay editable until the invoice is settled.</summary>
    public static bool IsEditable(InvoiceStatus status) =>
        status is not (InvoiceStatus.Paid or InvoiceStatus.Void);
}
