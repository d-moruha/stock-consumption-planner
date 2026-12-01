using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using StockConsumptionPlanner.App.Persistence;

namespace StockConsumptionPlanner.App.Features.MaterialDocuments.Shared;

public sealed record Mb51UpsertResult(int Inserted, int Updated, int Skipped);

public interface IMaterialDocumentRepository
{
    Task<Mb51UpsertResult> UpsertAsync(
        IReadOnlyList<Mb51Record> records,
        string sourceFileName,
        CancellationToken cancellationToken = default);

    Task<int> CountAsync(CancellationToken cancellationToken = default);
}

public sealed class EfCoreMaterialDocumentRepository(
    IDbContextFactory<PlannerDbContext> dbContextFactory,
    TimeProvider timeProvider) : IMaterialDocumentRepository
{
    private const int LookupChunkSize = 500;

    public async Task<Mb51UpsertResult> UpsertAsync(
        IReadOnlyList<Mb51Record> records,
        string sourceFileName,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(records);
        ArgumentNullException.ThrowIfNull(sourceFileName);

        if (records.Count == 0)
        {
            return new Mb51UpsertResult(0, 0, 0);
        }

        await using PlannerDbContext dbContext =
            await dbContextFactory.CreateDbContextAsync(cancellationToken);
        await using IDbContextTransaction transaction =
            await dbContext.Database.BeginTransactionAsync(cancellationToken);

        Dictionary<Mb51DocumentKey, MaterialDocumentItemEntity> existing =
            await LoadExistingAsync(dbContext, records, cancellationToken);
        DateTimeOffset now = timeProvider.GetUtcNow();
        string fileName = Truncate(
            sourceFileName,
            MaterialDocumentItemEntityConfiguration.SourceFileNameMaxLength);

        int inserted = 0;
        int updated = 0;
        int skipped = 0;
        foreach (Mb51Record record in records)
        {
            string rowHash = Mb51RowHash.Compute(record);
            if (!existing.TryGetValue(record.Key, out MaterialDocumentItemEntity? entity))
            {
                entity = new MaterialDocumentItemEntity
                {
                    RowHash = rowHash,
                    SourceFileName = fileName,
                    CreatedAtUtc = now,
                    UpdatedAtUtc = now
                };
                entity.CopyFrom(record);
                dbContext.MaterialDocumentItems.Add(entity);
                existing[record.Key] = entity;
                inserted++;
            }
            else if (string.Equals(entity.RowHash, rowHash, StringComparison.Ordinal))
            {
                skipped++;
            }
            else
            {
                entity.CopyFrom(record);
                entity.RowHash = rowHash;
                entity.SourceFileName = fileName;
                entity.UpdatedAtUtc = now;
                updated++;
            }
        }

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException exception)
        {
            throw new InvalidOperationException(
                "Material documents could not be saved, possibly because another import " +
                "changed the same documents. Run the import again.",
                exception);
        }

        return new Mb51UpsertResult(inserted, updated, skipped);
    }

    public async Task<int> CountAsync(CancellationToken cancellationToken = default)
    {
        await using PlannerDbContext dbContext =
            await dbContextFactory.CreateDbContextAsync(cancellationToken);
        return await dbContext.MaterialDocumentItems.CountAsync(cancellationToken);
    }

    private static async Task<Dictionary<Mb51DocumentKey, MaterialDocumentItemEntity>>
        LoadExistingAsync(
            PlannerDbContext dbContext,
            IReadOnlyList<Mb51Record> records,
            CancellationToken cancellationToken)
    {
        HashSet<Mb51DocumentKey> wanted = records.Select(record => record.Key).ToHashSet();
        Dictionary<Mb51DocumentKey, MaterialDocumentItemEntity> result = new();
        foreach (string[] documents in wanted
                     .Select(key => key.MaterialDocument)
                     .Distinct(StringComparer.Ordinal)
                     .Chunk(LookupChunkSize))
        {
            List<MaterialDocumentItemEntity> matches = await dbContext.MaterialDocumentItems
                .Where(item => documents.Contains(item.MaterialDocument))
                .ToListAsync(cancellationToken);
            foreach (MaterialDocumentItemEntity match in matches)
            {
                Mb51DocumentKey key = new(
                    match.MaterialDocument,
                    match.MaterialDocumentItem,
                    match.MaterialDocumentYear);
                if (wanted.Contains(key))
                {
                    result[key] = match;
                }
            }
        }

        return result;
    }

    private static string Truncate(string value, int maxLength)
    {
        return value.Length <= maxLength ? value : value[..maxLength];
    }
}
