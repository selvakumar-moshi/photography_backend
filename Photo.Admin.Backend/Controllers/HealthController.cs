// HealthController.cs
using Microsoft.AspNetCore.Mvc;

namespace Photo.Admin.Backend.Controllers
{
    [Route("[controller]")]
    [ApiController]
    public class HealthController : ControllerBase
    {
        private readonly IConfiguration _configuration;
        private readonly ILogger<HealthController> _logger;

        public HealthController(IConfiguration configuration, ILogger<HealthController> logger)
        {
            _configuration = configuration;
            _logger = logger;
        }

        /// <summary>
        /// Health check endpoint for Render.com and other monitoring
        /// </summary>
        [HttpGet]
        public IActionResult Get()
        {
            try
            {
                // Basic health check - just return OK
                return Ok(new
                {
                    status = "healthy",
                    timestamp = DateTime.UtcNow,
                    version = "1.0"
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Health check failed");
                return StatusCode(500, new { status = "unhealthy", error = ex.Message });
            }
        }

        /// <summary>
        /// Detailed health check with database verification
        /// </summary>
        [HttpGet("detailed")]
        public async Task<IActionResult> GetDetailed([FromServices] IServiceProvider serviceProvider)
        {
            var healthStatus = new
            {
                status = "healthy",
                timestamp = DateTime.UtcNow,
                database = "unknown",
                checks = new List<object>()
            };

            try
            {
                // Check database connectivity
                var connectionString = _configuration.GetConnectionString("DefaultConnection");
                if (!string.IsNullOrEmpty(connectionString))
                {
                    try
                    {
                        // Test database connection (you might want to use your existing services)
                        using var conn = new Npgsql.NpgsqlConnection(connectionString);
                        await conn.OpenAsync();

                        // Update health status with database check
                        var result = new
                        {
                            status = "healthy",
                            timestamp = DateTime.UtcNow,
                            database = "connected",
                            checks = new[]
                            {
                                new { name = "Database", status = "healthy", details = "Connection successful" }
                            }
                        };
                        return Ok(result);
                    }
                    catch (Exception dbEx)
                    {
                        _logger.LogError(dbEx, "Database health check failed");
                        var result = new
                        {
                            status = "unhealthy",
                            timestamp = DateTime.UtcNow,
                            database = "disconnected",
                            checks = new[]
                            {
                                new { name = "Database", status = "unhealthy", details = dbEx.Message }
                            }
                        };
                        return StatusCode(503, result);
                    }
                }
                else
                {
                    return Ok(healthStatus);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Health check failed");
                return StatusCode(500, new { status = "unhealthy", error = ex.Message });
            }
        }
    }
}