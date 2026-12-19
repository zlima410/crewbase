using FlooringManager.Application.Invoices;
using FlooringManager.Domain.Invoices;

namespace FlooringManager.UnitTests.Invoices;

public sealed class InvoiceTransitionsTests
{
    [Theory]
    [InlineData(InvoiceStatus.Draft, InvoiceStatus.Sent, true)]
    [InlineData(InvoiceStatus.Draft, InvoiceStatus.Paid, true)]
    [InlineData(InvoiceStatus.Sent, InvoiceStatus.PartiallyPaid, true)]
    [InlineData(InvoiceStatus.PartiallyPaid, InvoiceStatus.PartiallyPaid, true)]
    [InlineData(InvoiceStatus.PartiallyPaid, InvoiceStatus.Paid, true)]
    [InlineData(InvoiceStatus.Sent, InvoiceStatus.Void, true)]
    [InlineData(InvoiceStatus.Sent, InvoiceStatus.Draft, false)]
    [InlineData(InvoiceStatus.PartiallyPaid, InvoiceStatus.Sent, false)]
    [InlineData(InvoiceStatus.Paid, InvoiceStatus.Void, false)]
    [InlineData(InvoiceStatus.Void, InvoiceStatus.Draft, false)]
    public void CanMove(InvoiceStatus from, InvoiceStatus to, bool expected) =>
        Assert.Equal(expected, InvoiceTransitions.CanMove(from, to));

    [Theory]
    [InlineData(InvoiceStatus.Draft, true)]
    [InlineData(InvoiceStatus.PartiallyPaid, true)]
    [InlineData(InvoiceStatus.Paid, false)]
    [InlineData(InvoiceStatus.Void, false)]
    public void IsEditable(InvoiceStatus status, bool expected) =>
        Assert.Equal(expected, InvoiceTransitions.IsEditable(status));

    [Theory]
    [InlineData(InvoiceStatus.Sent, "2026-12-18", true)]
    [InlineData(InvoiceStatus.PartiallyPaid, "2026-12-18", true)]
    [InlineData(InvoiceStatus.Sent, "2026-12-19", false)]
    [InlineData(InvoiceStatus.Draft, "2026-01-01", false)]
    [InlineData(InvoiceStatus.Paid, "2026-01-01", false)]
    [InlineData(InvoiceStatus.Void, "2026-01-01", false)]
    public void IsOverdueOn_OnlyForMoneyStillExpectedAfterTheDueDate(InvoiceStatus status, string due, bool expected) =>
        Assert.Equal(expected, Invoice.IsOverdueOn(status, DateOnly.Parse(due), new DateOnly(2026, 12, 19)));

    [Fact]
    public void BalanceDue_IsZeroOnceVoided()
    {
        var invoice = new Invoice { Amount = 500m, AmountPaid = 100m };
        Assert.Equal(400m, invoice.BalanceDue);

        invoice.MarkVoid(DateTimeOffset.UtcNow);
        Assert.Equal(0m, invoice.BalanceDue);
    }
}
