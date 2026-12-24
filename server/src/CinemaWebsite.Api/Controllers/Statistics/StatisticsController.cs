using CinemaWebsite.BLL.Services.Statistics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CinemaWebsite.Api.Controllers.Statistics;

[ApiController]
[Authorize(Roles = "admin")]
[Route("api/admin/statistics")]
public class StatisticsController(StatisticsService statistics) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(DateOnly from, DateOnly to, CancellationToken token, string group = "day") =>
        Ok(await statistics.GetAsync(from, to, group, token));
}
