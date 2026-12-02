using Microsoft.EntityFrameworkCore;
using StockConsumptionPlanner.App.Features.FeatureConfiguration.Shared;
using StockConsumptionPlanner.App.Features.WbsHierarchy.Shared;
using StockConsumptionPlanner.App.Persistence;

namespace StockConsumptionPlanner.App.Features.FeatureConfiguration.SetFulfillmentConfiguration;

public sealed class SetFulfillmentConfigurationHandler(
    IDbContextFactory<PlannerDbContext> dbContextFactory,
    TimeProvider timeProvider)
{
    public const int MaxMovementTypes = 200;

    public async Task<FeatureConfigurationResult<FulfillmentConfigurationDto>> HandleAsync(
        SetFulfillmentConfigurationRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (Normalize(request.MovementTypes, out FeatureConfigurationError? validationError)
            is not HashSet<string> wanted)
        {
            return validationError!;
        }

        if (ValidateWbsMatching(request) is FeatureConfigurationError wbsError)
        {
            return wbsError;
        }

        await using PlannerDbContext dbContext =
            await dbContextFactory.CreateDbContextAsync(cancellationToken);
        FeatureConfigurationSettings settings = await dbContext.FeatureConfigurationSettings
            .SingleAsync(
                row => row.Id == FeatureConfigurationSettings.SingletonId,
                cancellationToken);
        if (settings.Revision != request.Revision)
        {
            return FeatureConfigurationError.StaleVersion();
        }

        settings.Revision++;
        settings.WbsMatching = request.WbsMatching;
        settings.WbsHierarchyLevel = request.WbsMatching == FulfillmentWbsMatching.HierarchyLevel
            ? request.WbsHierarchyLevel
            : null;
        settings.FulfillmentClosingDay = request.FulfillmentClosingDay;
        List<FulfillmentMovementType> existing = await dbContext.FulfillmentMovementTypes
            .ToListAsync(cancellationToken);
        dbContext.FulfillmentMovementTypes.RemoveRange(
            existing.Where(type => !wanted.Contains(type.MovementType)));
        DateTimeOffset now = timeProvider.GetUtcNow();
        foreach (string code in wanted.Except(existing.Select(type => type.MovementType)))
        {
            dbContext.FulfillmentMovementTypes.Add(new FulfillmentMovementType
            {
                MovementType = code,
                AddedAtUtc = now
            });
        }

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            return FeatureConfigurationError.StaleVersion();
        }

        return FeatureConfigurationResult<FulfillmentConfigurationDto>.Success(
            await dbContext.LoadFulfillmentConfigurationAsync(cancellationToken));
    }

    private static FeatureConfigurationError? ValidateWbsMatching(
        SetFulfillmentConfigurationRequest request)
    {
        if (!Enum.IsDefined(request.WbsMatching))
        {
            return FeatureConfigurationError.Validation(
                $"Unknown WBS matching '{request.WbsMatching}'.");
        }

        if (request.WbsMatching == FulfillmentWbsMatching.HierarchyLevel
            && request.WbsHierarchyLevel is not (>= 1 and <= WbsHierarchyRules.MaxDepth))
        {
            return FeatureConfigurationError.Validation(
                $"WBS hierarchy matching needs a level from 1 to {WbsHierarchyRules.MaxDepth}.");
        }

        if (request.FulfillmentClosingDay is < FulfillmentClosing.MinDay
            or > FulfillmentClosing.MaxDay)
        {
            return FeatureConfigurationError.Validation(
                $"The fulfillment closing day must be from {FulfillmentClosing.MinDay} "
                + $"to {FulfillmentClosing.MaxDay}.");
        }

        return null;
    }

    private static HashSet<string>? Normalize(
        IReadOnlyList<string>? values,
        out FeatureConfigurationError? error)
    {
        error = null;
        if (values is null)
        {
            error = FeatureConfigurationError.Validation("movementTypes is required.");
            return null;
        }

        HashSet<string> codes = new(StringComparer.Ordinal);
        foreach (string? value in values)
        {
            if (!MovementTypeCode.TryNormalize(value, out string? code))
            {
                error = FeatureConfigurationError.Validation(
                    $"'{value}' is not a movement type. A movement type is "
                    + $"1–{MovementTypeCode.MaxLength} letters or digits, such as 261.");
                return null;
            }

            codes.Add(code);
        }

        if (codes.Count > MaxMovementTypes)
        {
            error = FeatureConfigurationError.Validation(
                $"At most {MaxMovementTypes} movement types can be selected.");
            return null;
        }

        return codes;
    }
}
