using Microsoft.EntityFrameworkCore;
using StockConsumptionPlanner.App.Features.WbsHierarchy.Shared;
using StockConsumptionPlanner.App.Persistence;

namespace StockConsumptionPlanner.App.Features.WbsHierarchy.AssignWbsElements;

/// <summary>Sets or removes exact mappings. Last writer wins per WBS element.</summary>
public sealed class AssignWbsElementsHandler(
    IDbContextFactory<PlannerDbContext> dbContextFactory,
    TimeProvider timeProvider)
{
    public async Task<WbsHierarchyResult<AssignWbsElementsResultDto>> HandleAsync(
        AssignWbsElementsRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (Validate(request.WbsElements) is WbsHierarchyError validationError)
        {
            return validationError;
        }

        List<string> values = request.WbsElements!
            .Select(value => value.Trim())
            .Distinct(StringComparer.Ordinal)
            .ToList();

        await using PlannerDbContext dbContext =
            await dbContextFactory.CreateDbContextAsync(cancellationToken);
        if (request.NodeId is int nodeId
            && !await dbContext.WbsNodes.AnyAsync(n => n.Id == nodeId, cancellationToken))
        {
            return WbsHierarchyError.NodeNotFound(nodeId);
        }

        Dictionary<string, WbsElementMapping> existing = await dbContext.WbsElementMappings
            .Where(m => values.Contains(m.WbsElement))
            .ToDictionaryAsync(m => m.WbsElement, StringComparer.Ordinal, cancellationToken);

        DateTimeOffset now = timeProvider.GetUtcNow();
        foreach (string value in values)
        {
            existing.TryGetValue(value, out WbsElementMapping? mapping);
            if (request.NodeId is not int targetId)
            {
                if (mapping is not null)
                {
                    dbContext.WbsElementMappings.Remove(mapping);
                }
            }
            else if (mapping is null)
            {
                dbContext.WbsElementMappings.Add(new WbsElementMapping
                {
                    WbsElement = value,
                    NodeId = targetId,
                    MappedAtUtc = now
                });
            }
            else
            {
                mapping.NodeId = targetId;
                mapping.MappedAtUtc = now;
            }
        }

        WbsHierarchyError? error = await dbContext.TrySaveAsync(
            () => request.NodeId is int missing
                ? WbsHierarchyError.NodeNotFound(missing)
                : WbsHierarchyError.StaleVersion(),
            cancellationToken);
        return error
            ?? WbsHierarchyResult<AssignWbsElementsResultDto>.Success(
                new AssignWbsElementsResultDto(request.NodeId, values.Count));
    }

    private static WbsHierarchyError? Validate(IReadOnlyList<string>? values)
    {
        if (values is null || values.Count == 0)
        {
            return WbsHierarchyError.Validation("At least one WBS element is required.");
        }

        if (values.Count > WbsHierarchyRules.MaxMappingBatch)
        {
            return WbsHierarchyError.Validation(
                $"At most {WbsHierarchyRules.MaxMappingBatch} WBS elements can be changed "
                + "at once.");
        }

        foreach (string? value in values)
        {
            string trimmed = value?.Trim() ?? string.Empty;
            if (trimmed.Length == 0 || trimmed.Length > WbsHierarchyRules.MaxWbsElementLength)
            {
                return WbsHierarchyError.Validation(
                    $"WBS elements must be 1–{WbsHierarchyRules.MaxWbsElementLength} characters.");
            }

            if (!WbsElementCode.TryParse(trimmed, out _))
            {
                return WbsHierarchyError.Validation(
                    $"'{trimmed}' does not follow the WBS template TTT-XXXX-00-XXXXX.00[.00].");
            }
        }

        return null;
    }
}
