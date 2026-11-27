using AcxiomCRM.Common;
using AcxiomCRM.DTOs;
using AcxiomCRM.Models;
using AcxiomCRM.Services;
using AcxiomCRM.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AcxiomCRM.Controllers.Api;

[Route("api/leads")]
[Authorize(Roles = Roles.All)]
public class LeadsApiController : ApiControllerBase
{
    private readonly LeadService _leads;
    public LeadsApiController(LeadService leads) => _leads = leads;

    /// <summary>List leads in the caller's scope.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<LeadListItem>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<LeadListItem>>> GetAll(
        [FromQuery] string? search, [FromQuery] LeadStatus? status, [FromQuery] LeadSource? source, [FromQuery] string? assignedTo,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 10, [FromQuery] string? sortBy = null, [FromQuery] string? sortDir = "asc")
    {
        var q = new LeadListQuery
        {
            Search = search, Status = status, Source = source, AssignedTo = assignedTo,
            Page = page, PageSize = pageSize, SortBy = sortBy, SortDir = sortDir
        };
        return Ok(await _leads.GetListAsync(q));
    }

    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(LeadDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<LeadDto>> Get(int id)
    {
        var r = await _leads.GetAsync(id);
        return r.Succeeded ? Ok(LeadDto.From(r.Value!)) : Failure(r);
    }

    [HttpPost]
    [Consumes("application/json")]
    [ProducesResponseType(typeof(LeadDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<LeadDto>> Create([FromBody] LeadRequest request)
    {
        var r = await _leads.CreateAsync(request.ToForm());
        if (!r.Succeeded) return Failure(r);
        return CreatedAtAction(nameof(Get), new { id = r.Value!.LeadId }, LeadDto.From(r.Value));
    }

    [HttpPut("{id:int}")]
    [Consumes("application/json")]
    [ProducesResponseType(typeof(LeadDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<LeadDto>> Update(int id, [FromBody] LeadRequest request)
    {
        var r = await _leads.UpdateAsync(id, request.ToForm(id));
        return r.Succeeded ? Ok(LeadDto.From(r.Value!)) : Failure(r);
    }
}
