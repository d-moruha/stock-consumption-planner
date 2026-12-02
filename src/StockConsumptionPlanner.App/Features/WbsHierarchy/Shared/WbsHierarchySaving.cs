using Microsoft.EntityFrameworkCore;
using StockConsumptionPlanner.App.Persistence;

namespace StockConsumptionPlanner.App.Features.WbsHierarchy.Shared;

public static class WbsHierarchySaving
{
    public static WbsHierarchyError? EnsureRevision(this WbsHierarchyData data, int revision)
    {
        ArgumentNullException.ThrowIfNull(data);
        return data.Revision.Revision == revision ? null : WbsHierarchyError.StaleVersion();
    }

    /// <summary>Saves a structural or rule change and bumps the tree-wide revision.</summary>
    public static Task<WbsHierarchyError?> SaveRevisionAsync(
        this PlannerDbContext dbContext,
        WbsHierarchyData data,
        Func<WbsHierarchyError> onConstraintViolation,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(data);

        data.Revision.Revision++;
        return dbContext.TrySaveAsync(onConstraintViolation, cancellationToken);
    }

    public static async Task<WbsHierarchyError?> TrySaveAsync(
        this PlannerDbContext dbContext,
        Func<WbsHierarchyError> onConstraintViolation,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        ArgumentNullException.ThrowIfNull(onConstraintViolation);

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            return null;
        }
        catch (DbUpdateConcurrencyException)
        {
            return WbsHierarchyError.StaleVersion();
        }
        catch (DbUpdateException)
        {
            return onConstraintViolation();
        }
    }
}
