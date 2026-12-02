using Microsoft.EntityFrameworkCore;
using StockConsumptionPlanner.App.Persistence;

namespace StockConsumptionPlanner.App.Features.FeatureConfiguration.Shared;

public static class FulfillmentConfigurationQueries
{
    public static Task<FeatureConfigurationSettings> LoadFeatureSettingsAsync(
        this PlannerDbContext dbContext,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(dbContext);

        return dbContext.FeatureConfigurationSettings
            .AsNoTracking()
            .SingleAsync(
                row => row.Id == FeatureConfigurationSettings.SingletonId,
                cancellationToken);
    }

    public static async Task<FulfillmentRuleSettings> LoadFulfillmentRuleSettingsAsync(
        this PlannerDbContext dbContext,
        CancellationToken cancellationToken)
    {
        FeatureConfigurationSettings settings =
            await dbContext.LoadFeatureSettingsAsync(cancellationToken);
        List<string> movementTypes = await dbContext.FulfillmentMovementTypes
            .AsNoTracking()
            .Select(type => type.MovementType)
            .ToListAsync(cancellationToken);
        return new FulfillmentRuleSettings(
            movementTypes.Order(StringComparer.Ordinal).ToList(),
            settings.WbsMatching,
            settings.WbsHierarchyLevel,
            settings.FulfillmentClosingDay);
    }

    public static async Task<FulfillmentConfigurationDto> LoadFulfillmentConfigurationAsync(
        this PlannerDbContext dbContext,
        CancellationToken cancellationToken)
    {
        FeatureConfigurationSettings settings =
            await dbContext.LoadFeatureSettingsAsync(cancellationToken);
        HashSet<string> selected = (await dbContext.FulfillmentMovementTypes
                .Select(type => type.MovementType)
                .ToListAsync(cancellationToken))
            .ToHashSet(StringComparer.Ordinal);
        var imported = await dbContext.MaterialDocumentItems
            .GroupBy(item => new { item.MovementType, item.MovementTypeText })
            .Select(group => new
            {
                group.Key.MovementType,
                group.Key.MovementTypeText,
                Count = group.Count()
            })
            .ToListAsync(cancellationToken);

        Dictionary<string, ImportedMovementType> byCode = new(StringComparer.Ordinal);
        foreach (var row in imported)
        {
            string code = MovementTypeCode.TryNormalize(row.MovementType, out string? normalized)
                ? normalized
                : row.MovementType;
            if (!byCode.TryGetValue(code, out ImportedMovementType? entry))
            {
                entry = new ImportedMovementType();
                byCode[code] = entry;
            }

            entry.Add(row.MovementTypeText, row.Count);
        }

        foreach (string code in selected)
        {
            byCode.TryAdd(code, new ImportedMovementType());
        }

        List<FulfillmentMovementTypeDto> types = byCode
            .OrderBy(pair => pair.Key, StringComparer.Ordinal)
            .Select(pair => new FulfillmentMovementTypeDto(
                pair.Key,
                pair.Value.Text,
                pair.Value.Count,
                selected.Contains(pair.Key)))
            .ToList();
        return new FulfillmentConfigurationDto(
            settings.Revision,
            settings.WbsMatching,
            settings.WbsHierarchyLevel,
            types,
            settings.FulfillmentClosingDay);
    }

    private sealed class ImportedMovementType
    {
        private int _textCount;

        public string? Text { get; private set; }

        public int Count { get; private set; }

        public void Add(string? text, int count)
        {
            Count += count;
            if (!string.IsNullOrWhiteSpace(text) && count > _textCount)
            {
                Text = text;
                _textCount = count;
            }
        }
    }
}
