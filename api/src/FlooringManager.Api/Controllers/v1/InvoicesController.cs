using FlooringManager.Application.Invoices;
using FlooringManager.Domain.Invoices;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FlooringManager.Api.Controllers.v1;

/// <summary>Invoice status tracking only; no payments move through here (ADR-008).</summary>
[ApiController]
[Authorize]
public sealed class InvoicesController(IInvoiceService invoices) : ControllerBase
{
    [HttpGet("api/v1/invoices")]
    public async Task<ActionResult<InvoiceListResponse>> List(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25,
        [FromQuery] InvoiceStatus? status = null,
        [FromQuery] InvoiceListFilter? filter = null,
        [FromQuery] string? search = null,
        CancellationToken ct = default) =>
        Ok(await invoices.ListAsync(page, pageSize, status, filter, search, ct));

    [HttpGet("api/v1/invoices/{id:guid}")]
    public async Task<ActionResult<InvoiceResponse>> Get(Guid id, CancellationToken ct)
    {
        var invoice = await invoices.GetAsync(id, ct);
        return invoice is null ? NotFound() : Ok(invoice);
    }

    [HttpGet("api/v1/jobs/{jobId:guid}/invoice")]
    public async Task<ActionResult<InvoiceResponse>> GetForJob(Guid jobId, CancellationToken ct)
    {
        var invoice = await invoices.GetForJobAsync(jobId, ct);
        return invoice is null ? NotFound() : Ok(invoice);
    }

    [HttpPost("api/v1/jobs/{jobId:guid}/invoice")]
    public async Task<ActionResult<InvoiceResponse>> CreateForJob(
        Guid jobId, [FromBody] CreateInvoiceRequest request, CancellationToken ct)
    {
        var result = await invoices.CreateForJobAsync(jobId, request, ct);
        return result.Outcome switch
        {
            CreateInvoiceOutcome.NotFound => NotFound(),
            CreateInvoiceOutcome.JobNotCompleted => Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "Job cannot be invoiced yet.",
                detail: "Only a completed job can be invoiced."),
            CreateInvoiceOutcome.AlreadyInvoiced => Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "Job already has an invoice.",
                detail: $"This job is already invoiced as {result.Invoice!.InvoiceNumber}."),
            _ => CreatedAtAction(nameof(Get), new { id = result.Invoice!.Id }, result.Invoice)
        };
    }

    [HttpPut("api/v1/invoices/{id:guid}")]
    public async Task<ActionResult<InvoiceResponse>> Update(
        Guid id, [FromBody] UpdateInvoiceRequest request, CancellationToken ct) =>
        ToActionResult(await invoices.UpdateAsync(id, request, ct), null);

    [HttpPatch("api/v1/invoices/{id:guid}/status")]
    public async Task<ActionResult<InvoiceResponse>> UpdateStatus(
        Guid id, [FromBody] UpdateInvoiceStatusRequest request, CancellationToken ct) =>
        ToActionResult(await invoices.UpdateStatusAsync(id, request, ct), request.Status);

    private ActionResult<InvoiceResponse> ToActionResult(InvoiceChangeResult result, InvoiceStatus? requested) =>
        result.Outcome switch
        {
            InvoiceChangeOutcome.NotFound => NotFound(),
            InvoiceChangeOutcome.InvalidTransition => Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "Invoice status cannot change.",
                detail: $"A {result.From} invoice cannot move to {requested}."),
            InvoiceChangeOutcome.Locked => Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "Invoice cannot be edited.",
                detail: $"A {result.From} invoice is settled and can no longer be edited."),
            InvoiceChangeOutcome.InvalidAmount => Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "Invalid amount.",
                detail: result.Detail),
            _ => Ok(result.Invoice)
        };
}
