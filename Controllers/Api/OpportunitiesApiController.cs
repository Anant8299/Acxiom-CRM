using AcxiomCRM.Common;
using AcxiomCRM.DTOs;
using AcxiomCRM.Models;
using AcxiomCRM.Services;
using AcxiomCRM.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AcxiomCRM.Controllers.Api;

[Route("api/opportunities")]
[Authorize(Roles = Roles.All)]
public class OpportunitiesApiController : ApiControllerBase
{
    private readonly OpportunityService _opportunities;
    public OpportunitiesApiController(OpportunityService opportunities) => _opportunities = opportunities;

    /// <summary>List opportunities in the caller's scope.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<OpportunityListItem>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<OpportunityListItem>>> GetAll(
        [FromQuery] string? search, [FromQuery] OpportunityStage? stage, [FromQuery] OpportunityStatus? status,
        [FromQuery] string? assignedTo, [FromQuery] int page = 1, [FromQuery] int pageSize = 10,
        [FromQuery] string? sortBy = null, [FromQuery] string? sortDir = "asc")
    {
        var q = new OpportunityListQuery
        {
            Search = search, Stage = stage, Status = status, AssignedTo = assignedTo, Page = page, PageSize = pageSize,
            SortBy = sortBy, SortDir = sortDir
        };
        return Ok(await _opportunities.GetListAsync(q));
    }

    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(OpportunityDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<OpportunityDto>> Get(int id)
    {
        var r = await _opportunities.GetAsync(id);
        return r.Succeeded ? Ok(OpportunityDto.From(r.Value!)) : Failure(r);
    }

    [HttpPost]
    [Consumes("application/json")]
    [ProducesResponseType(typeof(OpportunityDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<OpportunityDto>> Create([FromBody] OpportunityRequest request)
    {
        var r = await _opportunities.CreateAsync(request.ToForm());
        if (!r.Succeeded) return Failure(r);
        return CreatedAtAction(nameof(Get), new { id = r.Value!.OpportunityId }, OpportunityDto.From(r.Value));
    }

    [HttpPut("{id:int}")]
    [Consumes("application/json")]
    [ProducesResponseType(typeof(OpportunityDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<OpportunityDto>> Update(int id, [FromBody] OpportunityRequest request)
    {
        var r = await _opportunities.UpdateAsync(id, request.ToForm(id));
        return r.Succeeded ? Ok(OpportunityDto.From(r.Value!)) : Failure(r);
    }
}
