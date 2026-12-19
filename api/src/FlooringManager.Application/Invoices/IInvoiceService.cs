using FlooringManager.Domain.Invoices;

namespace FlooringManager.Application.Invoices;

public interface IInvoiceService
{
    Task<InvoiceListResponse> ListAsync(
        int page, int pageSize, InvoiceStatus? status, InvoiceListFilter? filter, string? search, CancellationToken ct);

    Task<InvoiceResponse?> GetAsync(Guid id, CancellationToken ct);

    /// <summary>The job's invoice, or null when the job is not the caller's or has none.</summary>
    Task<InvoiceResponse?> GetForJobAsync(Guid jobId, CancellationToken ct);

    Task<CreateInvoiceResult> CreateForJobAsync(Guid jobId, CreateInvoiceRequest request, CancellationToken ct);

    Task<InvoiceChangeResult> UpdateAsync(Guid id, UpdateInvoiceRequest request, CancellationToken ct);

    Task<InvoiceChangeResult> UpdateStatusAsync(Guid id, UpdateInvoiceStatusRequest request, CancellationToken ct);
}
