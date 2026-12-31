using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudentLabor.Application.Features.Reports;

namespace StudentLabor.WebAPI.Controllers;

[ApiController]
[Authorize(Roles = "Admin")]
[Route("api/admin/reports/labor")]
public sealed class LaborReportController(
    LaborReportService service
) : ControllerBase
{
    [HttpGet]
    public Task<LaborReport> Get(
        CancellationToken ct,
        [FromQuery] string? faculty = null,
        [FromQuery] string? className = null,
        [FromQuery] string? cohort = null,
        [FromQuery] int? year = null,
        [FromQuery] int page = 1
    )
    {
        return service.GetAsync(
            faculty,
            className,
            cohort,
            year,
            page,
            ct
        );
    }

    [HttpGet("export")]
    public Task<LaborReport> Export(
        CancellationToken ct,
        [FromQuery] string? faculty = null,
        [FromQuery] string? className = null,
        [FromQuery] string? cohort = null,
        [FromQuery] int? year = null
    )
    {
        return service.GetAsync(
            faculty,
            className,
            cohort,
            year,
            1,
            ct,
            exportAll: true
        );
    }
}