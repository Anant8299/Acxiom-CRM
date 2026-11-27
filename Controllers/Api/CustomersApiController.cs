using AcxiomCRM.Common;
using AcxiomCRM.DTOs;
using AcxiomCRM.Models;
using AcxiomCRM.Services;
using AcxiomCRM.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AcxiomCRM.Controllers.Api;

[Route("api/customers")]
[Authorize(Roles = Roles.All)]
public class CustomersApiController : ApiControllerBase
{
    private readonly CustomerService _customers;
    public CustomersApiController(CustomerService customers) => _customers = customers;

    /// <summary>List customers in the caller's scope.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<CustomerListItem>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<CustomerListItem>>> GetAll(
        [FromQuery] string? search, [FromQuery] CustomerStatus? status, [FromQuery] string? assignedTo,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 10, [FromQuery] string? sortBy = null, [FromQuery] string? sortDir = "asc")
    {
        var q = new CustomerListQuery { Search = search, Status = status, AssignedTo = assignedTo, Page = page, PageSize = pageSize, SortBy = sortBy, SortDir = sortDir };
        return Ok(await _customers.GetListAsync(q));
    }

    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(CustomerDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CustomerDto>> Get(int id)
    {
        var r = await _customers.GetAsync(id);
        return r.Succeeded ? Ok(CustomerDto.From(r.Value!)) : Failure(r);
    }

    [HttpPost]
    [Consumes("application/json")]
    [ProducesResponseType(typeof(CustomerDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CustomerDto>> Create([FromBody] CustomerRequest request)
    {
        var r = await _customers.CreateAsync(request.ToForm());
        if (!r.Succeeded) return Failure(r);
        return CreatedAtAction(nameof(Get), new { id = r.Value!.CustomerId }, CustomerDto.From(r.Value));
    }

    [HttpPut("{id:int}")]
    [Consumes("application/json")]
    [ProducesResponseType(typeof(CustomerDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CustomerDto>> Update(int id, [FromBody] CustomerRequest request)
    {
        var r = await _customers.UpdateAsync(id, request.ToForm(id));
        return r.Succeeded ? Ok(CustomerDto.From(r.Value!)) : Failure(r);
    }

    [HttpDelete("{id:int}")]
    [ProducesResponseType(typeof(MessageDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<MessageDto>> Delete(int id)
    {
        var r = await _customers.DeleteAsync(id);
        return r.Succeeded ? Ok(new MessageDto("Customer deleted.")) : Failure(r);
    }
}
