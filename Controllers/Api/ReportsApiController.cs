using AcxiomCRM.Common;
using AcxiomCRM.Services;
using AcxiomCRM.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AcxiomCRM.Controllers.Api;

public record StagePipelineDto(string Stage, int Count, decimal Amount, decimal WeightedAmount);
public record OwnerPipelineDto(string OwnerId, string OwnerName, int OpenCount, decimal OpenAmount, decimal WeightedAmount);
public record PipelineReportDto(List<StagePipelineDto> ByStage, List<OwnerPipelineDto> ByOwner, decimal TotalOpenAmount, decimal TotalWeightedAmount);

[Route("api/reports")]
public class ReportsApiController : ApiControllerBase
{
    private readonly ReportService _reports;
    public ReportsApiController(ReportService reports) => _reports = reports;

    /// <summary>Stage-wise and owner-wise pipeline (Admin/Manager, scoped to the caller's team).</summary>
    [HttpGet("pipeline")]
    [Authorize(Roles = Roles.AdminOrManager)]
    [ProducesResponseType(typeof(PipelineReportDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<PipelineReportDto>> Pipeline([FromQuery] DateTime? from, [FromQuery] DateTime? to)
    {
        var r = await _reports.PipelineAsync(new ReportFilter { From = from, To = to });
        return Ok(new PipelineReportDto(
            r.ByStage.Select(s => new StagePipelineDto(s.Stage, s.Count, s.Amount, s.WeightedAmount)).ToList(),
            r.ByOwner.Select(o => new OwnerPipelineDto(o.OwnerId, o.OwnerName, o.OpenCount, o.OpenAmount, o.WeightedAmount)).ToList(),
            r.TotalOpenAmount, r.TotalWeightedAmount));
    }
}
