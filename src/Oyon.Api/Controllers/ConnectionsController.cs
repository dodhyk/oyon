using Microsoft.AspNetCore.Mvc;
using Oyon.Application.Connections;

namespace Oyon.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class ConnectionsController(
    DatabaseConnectionService connectionService,
    ILogger<ConnectionsController> logger) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ConnectionSummaryDto>>> List(CancellationToken cancellationToken)
    {
        var items = await connectionService.ListConnectionsAsync(cancellationToken);
        return Ok(items);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ConnectionSummaryDto>> GetById(Guid id, CancellationToken cancellationToken)
    {
        var item = await connectionService.GetConnectionAsync(id, cancellationToken);
        return item is null ? NotFound() : Ok(item);
    }

    [HttpPost]
    public async Task<ActionResult<ConnectionSummaryDto>> Create(
        [FromBody] CreateConnectionRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var created = await connectionService.CreateConnectionAsync(request, cancellationToken);
            // Log only non-sensitive metadata; never log request.Password.
            logger.LogInformation(
                "Created database connection {ConnectionId} for {ProviderType} host {Host}:{Port}",
                created.Id, created.ProviderType, created.Host, created.Port);

            return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "Invalid connection request.",
                Detail = ex.Message,
                Status = StatusCodes.Status400BadRequest
            });
        }
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var deleted = await connectionService.DeleteConnectionAsync(id, cancellationToken);
        return deleted ? NoContent() : NotFound();
    }
}
