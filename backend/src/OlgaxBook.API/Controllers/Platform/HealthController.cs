
using Microsoft.AspNetCore.Mvc;
using OlgaxBook.Infrastructure.Persistence;

namespace OlgaxBook.API.Controllers.Platform;

[ApiController]
[Route("api/health")]
public class HealthController : ControllerBase
{
    private readonly OlgaxBookDbContext _dbContext;
    private readonly ILogger<HealthController> _logger;

    public HealthController(
        OlgaxBookDbContext dbContext,
        ILogger<HealthController> logger)
    {
        _dbContext = dbContext;
        _logger = logger;
    }

    [HttpGet]
    public async Task<IActionResult> Get(
        CancellationToken cancellationToken)
    {
        try
        {
            var canConnect = await _dbContext.Database
                .CanConnectAsync(cancellationToken);

            if (!canConnect)
            {
                return StatusCode(
                    StatusCodes.Status503ServiceUnavailable,
                    new
                    {
                        status = "Unhealthy",
                        database = "Unavailable"
                    });
            }

            return Ok(new
            {
                status = "Healthy",
                database = "Connected"
            });
        }
        catch (Exception exception)
        {
            _logger.LogError(
                exception,
                "Database health check failed.");

            return StatusCode(
                StatusCodes.Status503ServiceUnavailable,
                new
                {
                    status = "Unhealthy",
                    database = "Unavailable"
                });
        }
    }
}
