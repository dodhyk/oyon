using Microsoft.AspNetCore.Mvc;
using Oyon.Application.Connections;
using Oyon.ComparisonEngine;

namespace Oyon.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class ComparisonController(IDatabaseQueryExecutor queryExecutor) : ControllerBase
{
    public sealed record ComparisonSideInput(
        TabularDataset? Dataset,
        string? RawText,
        string? Format,
        Guid? ConnectionId,
        string? SqlQuery);

    public sealed record CompareRequest(
        ComparisonSideInput Source,
        ComparisonSideInput Target,
        string? KeyColumn = null);

    [HttpPost]
    public async Task<ActionResult<DiffComparisonResult>> Compare(
        [FromBody] CompareRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var sourceData = await ResolveSideAsync(request.Source, cancellationToken);
            var targetData = await ResolveSideAsync(request.Target, cancellationToken);

            var result = DiffEngine.Compare(sourceData, targetData, request.KeyColumn);
            return Ok(result);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new ProblemDetails { Title = "Invalid comparison input.", Detail = ex.Message });
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new ProblemDetails { Title = "Connection not found.", Detail = ex.Message });
        }
        catch (NotSupportedException ex)
        {
            return BadRequest(new ProblemDetails { Title = "Unsupported provider.", Detail = ex.Message });
        }
    }

    private async Task<TabularDataset> ResolveSideAsync(
        ComparisonSideInput side,
        CancellationToken cancellationToken)
    {
        if (side.Dataset is not null)
        {
            return side.Dataset;
        }

        if (!string.IsNullOrWhiteSpace(side.RawText))
        {
            return DelimitedTextParser.Parse(side.RawText, side.Format ?? "csv");
        }

        if (side.ConnectionId is Guid connId && !string.IsNullOrWhiteSpace(side.SqlQuery))
        {
            var queryResult = await queryExecutor.ExecuteReadOnlyQueryAsync(connId, side.SqlQuery, cancellationToken);
            return new TabularDataset(queryResult.Columns, queryResult.Rows);
        }

        throw new ArgumentException("Each comparison side must provide either a Dataset or a ConnectionId with SqlQuery.");
    }
}
