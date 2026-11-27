using AcxiomCRM.Common;
using AcxiomCRM.DTOs;
using AcxiomCRM.Models;
using AcxiomCRM.Services;
using AcxiomCRM.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AcxiomCRM.Controllers.Api;

[Route("api/followups")]
[Authorize(Roles = Roles.All)]
public class FollowUpsApiController : ApiControllerBase
{
    private readonly FollowUpService _followUps;
    public FollowUpsApiController(FollowUpService followUps) => _followUps = followUps;

    /// <summary>List follow-ups in the caller's scope.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<FollowUpDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<FollowUpDto>>> GetAll(
        [FromQuery] FollowUpStatus? status, [FromQuery] DateTime? from, [FromQuery] DateTime? to,
        [FromQuery] string? assignedTo, [FromQuery] int? customerId, [FromQuery] int? leadId,
        [FromQuery] bool overdue = false, [FromQuery] int page = 1, [FromQuery] int pageSize = 10,
        [FromQuery] string? sortBy = null, [FromQuery] string? sortDir = "asc")
    {
        var q = new FollowUpListQuery
        {
            Status = status, From = from, To = to, AssignedTo = assignedTo, CustomerId = customerId, LeadId = leadId,
            Overdue = overdue, Page = page, PageSize = pageSize, SortBy = sortBy, SortDir = sortDir
        };
        return Ok(await _followUps.GetListAsync(q));
    }

    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(FollowUpDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<FollowUpDto>> Get(int id)
    {
        var r = await _followUps.GetAsync(id);
        return r.Succeeded ? Ok(FollowUpDto.From(r.Value!)) : Failure(r);
    }

    [HttpPost]
    [Consumes("application/json")]
    [ProducesResponseType(typeof(FollowUpDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<FollowUpDto>> Create([FromBody] FollowUpRequest request)
    {
        var r = await _followUps.CreateAsync(request.ToForm());
        if (!r.Succeeded) return Failure(r);
        return CreatedAtAction(nameof(Get), new { id = r.Value!.FollowUpId }, FollowUpDto.From(r.Value));
    }
}
