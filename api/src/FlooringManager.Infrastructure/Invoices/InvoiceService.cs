using FlooringManager.Application.Auth;
using FlooringManager.Application.Common;
using FlooringManager.Application.Invoices;
using FlooringManager.Domain.Invoices;
using FlooringManager.Domain.Jobs;
using FlooringManager.Infrastructure.Common;
using FlooringManager.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FlooringManager.Infrastructure.Invoices;

public sealed class InvoiceService(
    ApplicationDbContext db,
    ICurrentUserService currentUserService,
    ICompanySequenceAllocator sequences,
    TimeProvider timeProvider) : IInvoiceService
{
    /// <summary>Default payment terms when the office does not pick a due date.</summary>
    public const int DefaultTermsDays = 30;

    public async Task<InvoiceListResponse> ListAsync(
        int page, int pageSize, InvoiceStatus? status, InvoiceListFilter? filter, string? search, CancellationToken ct)
    {
        var user = await currentUserService.RequireAsync(ct);
        var today = CompanyToday(user.CompanyTimeZoneId);

        page = page < 1 ? 1 : page;
        pageSize = pageSize is < 1 or > 100 ? 25 : pageSize;

        var all = db.Invoices.AsNoTracking().ForCompany(user.CompanyId);
        var query = all;

        if (status is not null) query = query.Where(i => i.Status == status);

        query = filter switch
        {
            InvoiceListFilter.Outstanding => query.Where(i =>
                i.Status == InvoiceStatus.Sent || i.Status == InvoiceStatus.PartiallyPaid),
            InvoiceListFilter.Overdue => query.Where(i =>
                (i.Status == InvoiceStatus.Sent || i.Status == InvoiceStatus.PartiallyPaid) && i.DueDate < today),
            _ => query
        };

        if (!string.IsNullOrWhiteSpace(search))
            query = ApplySearch(query, search.Trim());

        var total = await query.CountAsync(ct);

        // Ordered by dates rather than amounts: SQLite (tests) cannot ORDER BY decimal.
        var rows = await query
            .Join(db.Jobs, i => i.JobId, j => j.Id, (i, j) => new { i, j.JobNumber })
            .Join(db.Customers, x => x.i.CustomerId, c => c.Id, (x, c) => new { x.i, x.JobNumber, c.FirstName, c.LastName })
            .OrderBy(x => x.i.Status == InvoiceStatus.Paid || x.i.Status == InvoiceStatus.Void)
            .ThenBy(x => x.i.DueDate)
            .ThenByDescending(x => x.i.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        var items = rows.Select(r => new InvoiceListItem(
            r.i.Id,
            r.i.InvoiceNumber,
            r.i.Status,
            r.i.JobId,
            r.JobNumber,
            r.i.CustomerId,
            $"{r.FirstName} {r.LastName}",
            r.i.Amount,
            r.i.BalanceDue,
            r.i.DueDate,
            Invoice.IsOverdueOn(r.i.Status, r.i.DueDate, today),
            r.i.CreatedAt)).ToList();

        // Summed in memory: open invoices are a small set per company, and SQLite cannot
        // aggregate decimals server-side.
        var open = await all
            .Where(i => i.Status == InvoiceStatus.Sent || i.Status == InvoiceStatus.PartiallyPaid)
            .Select(i => new { i.Status, i.Amount, i.AmountPaid, i.DueDate })
            .ToListAsync(ct);

        var overdue = open.Where(i => Invoice.IsOverdueOn(i.Status, i.DueDate, today)).ToList();
        var summary = new InvoiceSummary(
            open.Count,
            open.Sum(i => Math.Max(i.Amount - i.AmountPaid, 0m)),
            overdue.Count,
            overdue.Sum(i => Math.Max(i.Amount - i.AmountPaid, 0m)));

        return new InvoiceListResponse(items, page, pageSize, total, summary);
    }

    public async Task<InvoiceResponse?> GetAsync(Guid id, CancellationToken ct)
    {
        var user = await currentUserService.RequireAsync(ct);
        return await LoadAsync(user, i => i.Id == id, ct);
    }

    public async Task<InvoiceResponse?> GetForJobAsync(Guid jobId, CancellationToken ct)
    {
        var user = await currentUserService.RequireAsync(ct);
        return await LoadAsync(user, i => i.JobId == jobId, ct);
    }

    public async Task<CreateInvoiceResult> CreateForJobAsync(Guid jobId, CreateInvoiceRequest request, CancellationToken ct)
    {
        var user = await currentUserService.RequireAsync(ct);

        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        var job = await db.Jobs
            .AsNoTracking()
            .ForCompany(user.CompanyId)
            .FirstOrDefaultAsync(j => j.Id == jobId, ct);

        if (job is null) return new CreateInvoiceResult(CreateInvoiceOutcome.NotFound, null);

        var existing = await LoadAsync(user, i => i.JobId == jobId, ct);
        if (existing is not null) return new CreateInvoiceResult(CreateInvoiceOutcome.AlreadyInvoiced, existing);

        if (job.Status != JobStatus.Completed)
            return new CreateInvoiceResult(CreateInvoiceOutcome.JobNotCompleted, null);

        var amount = request.Amount ?? await db.Estimates
            .AsNoTracking()
            .ForCompany(user.CompanyId)
            .Where(e => e.Id == job.EstimateId)
            .Select(e => e.Total)
            .FirstOrDefaultAsync(ct);

        var dueDate = request.DueDate ?? CompanyToday(user.CompanyTimeZoneId).AddDays(DefaultTermsDays);

        var number = await sequences.NextAsync(user.CompanyId, SequencePrefixes.Invoice, ct);
        var invoice = Invoice.ForJob(
            job, number, decimal.Round(amount, 2), dueDate, OptionalText.Normalize(request.Notes), timeProvider.GetUtcNow());

        db.Invoices.Add(invoice);

        try
        {
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch (DbUpdateException ex) when (DbErrors.IsUniqueViolation(ex))
        {
            // A second tab created the job's invoice between our check and insert.
            await transaction.RollbackAsync(ct);
            db.ChangeTracker.Clear();

            var raced = await LoadAsync(user, i => i.JobId == jobId, ct);
            if (raced is not null) return new CreateInvoiceResult(CreateInvoiceOutcome.AlreadyInvoiced, raced);

            throw;
        }

        var created = await LoadAsync(user, i => i.Id == invoice.Id, ct)
            ?? throw new InvalidOperationException("Created the invoice but could not reload it.");

        return new CreateInvoiceResult(CreateInvoiceOutcome.Created, created);
    }

    public async Task<InvoiceChangeResult> UpdateAsync(Guid id, UpdateInvoiceRequest request, CancellationToken ct)
    {
        var user = await currentUserService.RequireAsync(ct);

        var invoice = await db.Invoices.ForCompany(user.CompanyId).FirstOrDefaultAsync(i => i.Id == id, ct);
        if (invoice is null) return new InvoiceChangeResult(InvoiceChangeOutcome.NotFound, null);

        if (!InvoiceTransitions.IsEditable(invoice.Status))
            return new InvoiceChangeResult(InvoiceChangeOutcome.Locked, null, invoice.Status);

        var amount = decimal.Round(request.Amount!.Value, 2);
        if (invoice.Status == InvoiceStatus.PartiallyPaid && amount <= invoice.AmountPaid)
            return new InvoiceChangeResult(
                InvoiceChangeOutcome.InvalidAmount, null, invoice.Status,
                $"The amount must be more than the {invoice.AmountPaid:0.00} already paid. Mark it paid instead.");

        invoice.Amount = amount;
        invoice.DueDate = request.DueDate!.Value;
        invoice.Notes = OptionalText.Normalize(request.Notes);
        invoice.UpdatedAt = timeProvider.GetUtcNow();

        await db.SaveChangesAsync(ct);

        return new InvoiceChangeResult(InvoiceChangeOutcome.Updated, await LoadAsync(user, i => i.Id == id, ct));
    }

    public async Task<InvoiceChangeResult> UpdateStatusAsync(
        Guid id, UpdateInvoiceStatusRequest request, CancellationToken ct)
    {
        var user = await currentUserService.RequireAsync(ct);
        var status = request.Status!.Value;

        var invoice = await db.Invoices.ForCompany(user.CompanyId).FirstOrDefaultAsync(i => i.Id == id, ct);
        if (invoice is null) return new InvoiceChangeResult(InvoiceChangeOutcome.NotFound, null);

        // Re-sending the current status is a harmless retry, except for PartiallyPaid,
        // where the same status with a new amount records another payment.
        if (invoice.Status == status && status != InvoiceStatus.PartiallyPaid)
            return new InvoiceChangeResult(InvoiceChangeOutcome.Unchanged, await LoadAsync(user, i => i.Id == id, ct));

        if (!InvoiceTransitions.CanMove(invoice.Status, status))
            return new InvoiceChangeResult(InvoiceChangeOutcome.InvalidTransition, null, invoice.Status);

        var now = timeProvider.GetUtcNow();

        switch (status)
        {
            case InvoiceStatus.Sent:
                invoice.MarkSent(now);
                break;

            case InvoiceStatus.PartiallyPaid:
                var paid = decimal.Round(request.AmountPaid!.Value, 2);
                if (paid >= invoice.Amount)
                    return new InvoiceChangeResult(
                        InvoiceChangeOutcome.InvalidAmount, null, invoice.Status,
                        "A partial payment must be less than the invoice amount. Mark it paid instead.");
                if (paid < invoice.AmountPaid)
                    return new InvoiceChangeResult(
                        InvoiceChangeOutcome.InvalidAmount, null, invoice.Status,
                        $"The amount paid so far cannot go down from {invoice.AmountPaid:0.00}.");
                invoice.RecordPartialPayment(paid, now);
                break;

            case InvoiceStatus.Paid:
                invoice.MarkPaid(request.PaidDate ?? CompanyToday(user.CompanyTimeZoneId), now);
                break;

            case InvoiceStatus.Void:
                invoice.MarkVoid(now);
                break;
        }

        await db.SaveChangesAsync(ct);

        return new InvoiceChangeResult(InvoiceChangeOutcome.Updated, await LoadAsync(user, i => i.Id == id, ct));
    }

    /// <summary>
    /// Today's date where the company works (ADR-012). A company that has not set its
    /// zone yet falls back to UTC here rather than failing: a due date that is off by
    /// a few hours is better than an invoice screen that will not load.
    /// </summary>
    private DateOnly CompanyToday(string? timeZoneId)
    {
        var now = timeProvider.GetUtcNow();

        if (!string.IsNullOrWhiteSpace(timeZoneId)
            && TimeZoneInfo.TryFindSystemTimeZoneById(timeZoneId, out var zone))
            return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, zone).DateTime);

        return DateOnly.FromDateTime(now.UtcDateTime);
    }

    private IQueryable<Invoice> ApplySearch(IQueryable<Invoice> query, string search)
    {
        var pattern = $"%{search.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_")}%";

        if (db.Database.IsNpgsql())
        {
            return query.Where(i =>
                EF.Functions.ILike(i.InvoiceNumber, pattern) ||
                db.Jobs.Any(j => j.Id == i.JobId && EF.Functions.ILike(j.JobNumber, pattern)) ||
                db.Customers.Any(c => c.Id == i.CustomerId && (
                    EF.Functions.ILike(c.FirstName, pattern) ||
                    EF.Functions.ILike(c.LastName, pattern) ||
                    EF.Functions.ILike(c.FirstName + " " + c.LastName, pattern))));
        }

        return query.Where(i =>
            EF.Functions.Like(i.InvoiceNumber, pattern) ||
            db.Jobs.Any(j => j.Id == i.JobId && EF.Functions.Like(j.JobNumber, pattern)) ||
            db.Customers.Any(c => c.Id == i.CustomerId && (
                EF.Functions.Like(c.FirstName, pattern) ||
                EF.Functions.Like(c.LastName, pattern) ||
                EF.Functions.Like(c.FirstName + " " + c.LastName, pattern))));
    }

    private async Task<InvoiceResponse?> LoadAsync(
        CurrentUser user, System.Linq.Expressions.Expression<Func<Invoice, bool>> predicate, CancellationToken ct)
    {
        var invoice = await db.Invoices
            .AsNoTracking()
            .ForCompany(user.CompanyId)
            .FirstOrDefaultAsync(predicate, ct);

        if (invoice is null) return null;

        var job = await db.Jobs
            .AsNoTracking()
            .Where(j => j.Id == invoice.JobId)
            .Select(j => new { j.JobNumber, j.PropertyId })
            .FirstAsync(ct);

        var customer = await db.Customers
            .AsNoTracking()
            .Where(c => c.Id == invoice.CustomerId)
            .Select(c => new { c.FirstName, c.LastName, c.Phone, c.Email })
            .FirstAsync(ct);

        var property = await db.Properties
            .AsNoTracking()
            .Where(p => p.Id == job.PropertyId)
            .Select(p => new { p.StreetAddress, p.City, p.State, p.PostalCode })
            .FirstAsync(ct);

        return new InvoiceResponse(
            invoice.Id,
            invoice.InvoiceNumber,
            invoice.Status,
            invoice.JobId,
            job.JobNumber,
            invoice.CustomerId,
            $"{customer.FirstName} {customer.LastName}",
            customer.Phone,
            customer.Email,
            AddressText.Format(property.StreetAddress, property.City, property.State, property.PostalCode),
            invoice.Amount,
            invoice.AmountPaid,
            invoice.BalanceDue,
            invoice.DueDate,
            Invoice.IsOverdueOn(invoice.Status, invoice.DueDate, CompanyToday(user.CompanyTimeZoneId)),
            invoice.SentAt,
            invoice.PaidDate,
            invoice.Notes,
            invoice.CreatedAt,
            invoice.UpdatedAt,
            InvoiceTransitions.From(invoice.Status));
    }
}
