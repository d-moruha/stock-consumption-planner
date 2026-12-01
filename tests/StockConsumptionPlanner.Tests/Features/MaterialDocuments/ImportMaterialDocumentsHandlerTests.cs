using Microsoft.EntityFrameworkCore;
using StockConsumptionPlanner.App.Features.MaterialDocuments;
using StockConsumptionPlanner.App.Features.MaterialDocuments.ImportMaterialDocuments;
using StockConsumptionPlanner.App.Features.MaterialDocuments.Shared;
using StockConsumptionPlanner.App.Persistence;
using StockConsumptionPlanner.Tests.Features.ConsumptionPlans;
using static StockConsumptionPlanner.Tests.Features.MaterialDocuments.Mb51TestWorkbook;

namespace StockConsumptionPlanner.Tests.Features.MaterialDocuments;

public sealed class ImportMaterialDocumentsHandlerTests
{
    private static readonly DateTimeOffset November10 = new(2026, 11, 10, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Import_NewRows_AreInsertedWithHashAndAudit()
    {
        await using ConsumptionPlanTestHost host = await StartHostAsync();

        Mb51ImportResultDto result = await ImportAsync(
            host,
            "mb51_november.xlsx",
            Row(item: "1"),
            Row(item: "2"));

        Assert.Equal((2, 0, 0, 0), Counts(result));
        Assert.Equal(2, result.TotalRowsProcessed);
        Assert.Equal(SheetName, result.SheetName);
        List<MaterialDocumentItemEntity> stored = await LoadAsync(host);
        Assert.Equal(["0001", "0002"], stored.Select(item => item.MaterialDocumentItem));
        MaterialDocumentItemEntity first = stored[0];
        Assert.Equal(Mb51RowHash.Compute(first.ToRecord()), first.RowHash);
        Assert.Equal("mb51_november.xlsx", first.SourceFileName);
        Assert.Equal(November10, first.CreatedAtUtc);
        Assert.Equal(November10, first.UpdatedAtUtc);
        Assert.Equal(-5m, first.Quantity);
        Assert.Equal(new DateOnly(2026, 11, 3), first.PostingDate);
    }

    [Fact]
    public async Task Import_SameFileTwice_SkipsUnchangedRows()
    {
        await using ConsumptionPlanTestHost host = await StartHostAsync();
        await ImportAsync(host, "first.xlsx", Row(item: "1"), Row(item: "2"));
        host.Clock.Advance(TimeSpan.FromHours(1));

        Mb51ImportResultDto result = await ImportAsync(
            host,
            "second.xlsx",
            Row(item: "1"),
            Row(item: "2"));

        Assert.Equal((0, 0, 2, 0), Counts(result));
        Assert.All(await LoadAsync(host), item =>
        {
            Assert.Equal("first.xlsx", item.SourceFileName);
            Assert.Equal(November10, item.UpdatedAtUtc);
        });
    }

    [Fact]
    public async Task Import_ChangedRow_IsUpdatedInPlace()
    {
        await using ConsumptionPlanTestHost host = await StartHostAsync();
        await ImportAsync(host, "first.xlsx", Row(item: "1"), Row(item: "2"));
        int originalId = (await LoadAsync(host))[0].Id;
        host.Clock.Advance(TimeSpan.FromHours(1));

        Mb51ImportResultDto result = await ImportAsync(
            host,
            "second.xlsx",
            Row(item: "1", quantity: "6,250-"),
            Row(item: "2"));

        Assert.Equal((0, 1, 1, 0), Counts(result));
        List<MaterialDocumentItemEntity> stored = await LoadAsync(host);
        Assert.Equal(2, stored.Count);
        MaterialDocumentItemEntity updated = stored[0];
        Assert.Equal(originalId, updated.Id);
        Assert.Equal(-6.25m, updated.Quantity);
        Assert.Equal("second.xlsx", updated.SourceFileName);
        Assert.Equal(November10, updated.CreatedAtUtc);
        Assert.Equal(November10.AddHours(1), updated.UpdatedAtUtc);
        Assert.Equal(Mb51RowHash.Compute(updated.ToRecord()), updated.RowHash);
    }

    [Fact]
    public async Task Import_UnmappedOptionalColumns_ClearStoredValues()
    {
        await using ConsumptionPlanTestHost host = await StartHostAsync();
        await ImportAsync(host, "full.xlsx", Row());

        using MemoryStream workbook = Create(Row());
        Mb51ImportResultDto result = await host.Get<IMaterialDocumentImporter>()
            .ImportAsync(workbook, "required-only.xlsx", RequiredMapping());

        Assert.Equal((0, 1, 0, 0), Counts(result));
        MaterialDocumentItemEntity stored = Assert.Single(await LoadAsync(host));
        Assert.Null(stored.WbsElement);
        Assert.Null(stored.AmountInLocalCurrency);
        Assert.Equal("1000123", stored.Material);
    }

    [Fact]
    public async Task Import_NeverDeletesHistory_AndSavesValidRowsWhenOthersFail()
    {
        await using ConsumptionPlanTestHost host = await StartHostAsync();
        await ImportAsync(host, "october.xlsx", Row(document: "4900000001"));

        Mb51ImportResultDto result = await ImportAsync(
            host,
            "november.xlsx",
            Row(document: "4900000002"),
            Row(document: "4900000003", quantity: "abc"),
            Row(document: "4900000004"),
            Row(document: "4900000004"));

        Assert.Equal((1, 0, 0, 3), Counts(result));
        Assert.Equal(
            ["4900000001", "4900000002"],
            (await LoadAsync(host)).Select(item => item.MaterialDocument));
        Assert.Equal(
            [
                Mb51RowErrorCode.InvalidValue,
                Mb51RowErrorCode.DuplicateKey,
                Mb51RowErrorCode.DuplicateKey
            ],
            result.RowErrors.Select(error => error.Code));
    }

    [Fact]
    public async Task Import_KeyDiffersOnlyByYear_IsANewRow()
    {
        await using ConsumptionPlanTestHost host = await StartHostAsync();
        Dictionary<Mb51Field, object?> previousYear = Row();
        previousYear[Mb51Field.MaterialDocumentYear] = 2025;

        Mb51ImportResultDto result = await ImportAsync(host, "years.xlsx", Row(), previousYear);

        Assert.Equal((2, 0, 0, 0), Counts(result));
        Assert.Equal(2, await host.Get<IMaterialDocumentRepository>().CountAsync());
    }

    [Fact]
    public async Task Schema_HasUniqueKeyAndLookupIndexes()
    {
        await using ConsumptionPlanTestHost host = await StartHostAsync();
        await using PlannerDbContext dbContext = await host
            .Get<IDbContextFactory<PlannerDbContext>>()
            .CreateDbContextAsync();

        Microsoft.EntityFrameworkCore.Metadata.IEntityType entity = dbContext.Model
            .FindEntityType(typeof(MaterialDocumentItemEntity))!;
        List<(string Columns, bool IsUnique)> indexes = entity.GetIndexes()
            .Select(index => (
                string.Join(",", index.Properties.Select(property => property.Name)),
                index.IsUnique))
            .ToList();

        Assert.Equal("MaterialDocumentItems", entity.GetTableName());
        Assert.Contains(
            ("MaterialDocument,MaterialDocumentItem,MaterialDocumentYear", true),
            indexes);
        Assert.Contains(("PostingDate", false), indexes);
        Assert.Contains(("Material", false), indexes);
        Assert.Contains(("MovementType", false), indexes);
    }

    internal static Task<ConsumptionPlanTestHost> StartHostAsync()
    {
        return ConsumptionPlanTestHost.StartAsync(
            November10,
            services => services.AddMaterialDocumentsFeature());
    }

    private static async Task<Mb51ImportResultDto> ImportAsync(
        ConsumptionPlanTestHost host,
        string fileName,
        params Dictionary<Mb51Field, object?>[] rows)
    {
        using MemoryStream workbook = Create(rows);
        return await host.Get<IMaterialDocumentImporter>()
            .ImportAsync(workbook, fileName, FullMapping());
    }

    private static async Task<List<MaterialDocumentItemEntity>> LoadAsync(
        ConsumptionPlanTestHost host)
    {
        await using PlannerDbContext dbContext = await host
            .Get<IDbContextFactory<PlannerDbContext>>()
            .CreateDbContextAsync();
        return await dbContext.MaterialDocumentItems
            .AsNoTracking()
            .OrderBy(item => item.MaterialDocument)
            .ThenBy(item => item.MaterialDocumentItem)
            .ToListAsync();
    }

    private static (int Inserted, int Updated, int Skipped, int Errors) Counts(
        Mb51ImportResultDto result)
    {
        return (result.Inserted, result.Updated, result.Skipped, result.Errors);
    }
}
