using InvoiceFlow.Api.Dtos;
using InvoiceFlow.Application.Exceptions;
using InvoiceFlow.Application.Invoices;
using Microsoft.AspNetCore.Mvc;

namespace InvoiceFlow.Api.Controllers;

[ApiController]
[Route("api/invoices")]
public sealed class InvoicesController(IInvoiceService invoiceService) : ControllerBase
{
    [HttpPost]
    [ProducesResponseType(typeof(InvoiceResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<InvoiceResponse>> Create(
        [FromBody] CreateInvoiceApiRequest request,
        CancellationToken cancellationToken)
    {
        if (!request.CustomerId.HasValue || !request.IssueDate.HasValue || !request.DueDate.HasValue)
        {
            throw new ValidationException("Customer ID, issue date and due date are required.");
        }

        var items = request.Items?
            .Select(item => new InvoiceItemRequest(item.Description, item.Quantity, item.UnitPrice))
            .ToList();

        var response = await invoiceService.CreateAsync(
            new CreateInvoiceRequest(
                request.CustomerId.Value,
                request.InvoiceNumber,
                request.IssueDate.Value,
                request.DueDate.Value,
                items),
            cancellationToken);

        return CreatedAtAction(nameof(GetById), new { id = response.Id }, response);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(InvoiceResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<InvoiceResponse>> GetById(
        Guid id,
        CancellationToken cancellationToken)
    {
        return Ok(await invoiceService.GetByIdAsync(id, cancellationToken));
    }

    [HttpGet]
    [ProducesResponseType(typeof(PagedResponse<InvoiceListResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResponse<InvoiceListResponse>>> GetAll(
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await invoiceService.GetAllAsync(
            pageNumber,
            pageSize,
            cancellationToken);

        return Ok(new PagedResponse<InvoiceListResponse>(
            result.Items,
            result.PageNumber,
            result.PageSize,
            result.TotalCount));
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType(typeof(InvoiceResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<InvoiceResponse>> Update(
        Guid id,
        [FromBody] UpdateInvoiceApiRequest request,
        CancellationToken cancellationToken)
    {
        if (!request.IssueDate.HasValue || !request.DueDate.HasValue)
        {
            throw new ValidationException("Issue date and due date are required.");
        }

        var response = await invoiceService.UpdateAsync(
            id,
            new Application.Invoices.UpdateInvoiceRequest(request.IssueDate.Value, request.DueDate.Value),
            cancellationToken);

        return Ok(response);
    }

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await invoiceService.DeleteAsync(id, cancellationToken);
        return NoContent();
    }

    [HttpPost("{id:guid}/items")]
    [ProducesResponseType(typeof(InvoiceResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<InvoiceResponse>> AddItem(
        Guid id,
        [FromBody] CreateInvoiceItemApiRequest request,
        CancellationToken cancellationToken)
    {
        var response = await invoiceService.AddItemAsync(
            id,
            new InvoiceItemRequest(request.Description, request.Quantity, request.UnitPrice),
            cancellationToken);

        return Ok(response);
    }

    [HttpPost("{id:guid}/send")]
    [ProducesResponseType(typeof(InvoiceResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<InvoiceResponse>> Send(
        Guid id,
        CancellationToken cancellationToken)
    {
        return Ok(await invoiceService.SendAsync(id, cancellationToken));
    }

    [HttpPost("{id:guid}/mark-overdue")]
    [ProducesResponseType(typeof(InvoiceResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<InvoiceResponse>> MarkOverdue(
        Guid id,
        CancellationToken cancellationToken)
    {
        return Ok(await invoiceService.MarkAsOverdueAsync(id, cancellationToken));
    }

    [HttpPost("{id:guid}/mark-paid")]
    [ProducesResponseType(typeof(InvoiceResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<InvoiceResponse>> MarkPaid(
        Guid id,
        CancellationToken cancellationToken)
    {
        return Ok(await invoiceService.MarkAsPaidAsync(id, cancellationToken));
    }
}
