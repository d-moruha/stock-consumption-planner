using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using StockConsumptionPlanner.App.Persistence;

namespace StockConsumptionPlanner.App.Features.StockReport.Shared;

public interface IStockReportRepository
{
    Task SaveCurrentAsync(StockReportBatch batch, CancellationToken cancellationToken = default);

    Task<StockReportBatch?> GetCurrentAsync(CancellationToken cancellationToken = default);

    Task<StockReportSummary?> GetCurrentSummaryAsync(CancellationToken cancellationToken = default);

    Task<StockReportItemsPage> GetCurrentItemsPageAsync(
        string? search,
        int? page,
        int? pageSize,
        CancellationToken cancellationToken = default);

    Task ClearAsync(CancellationToken cancellationToken = default);
}

public sealed class EfCoreStockReportRepository(
    IDbContextFactory<PlannerDbContext> dbContextFactory,
    IEnumerable<IStockPromotionParticipant> promotionParticipants)
    : IStockReportRepository
{
    public const int DefaultChunkSize = 2000;

    public Task SaveCurrentAsync(StockReportBatch batch, CancellationToken cancellationToken = default)
    {
        return SaveCurrentAsync(batch, purgeSupersededImmediately: true, DefaultChunkSize, cancellationToken);
    }

    public async Task<int> SaveCurrentAsync(
        StockReportBatch batch,
        bool purgeSupersededImmediately,
        int chunkSize = DefaultChunkSize,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(batch);
        int effectiveChunkSize = Math.Max(1, chunkSize);

        int newBatchId = await StageBatchInChunksAsync(batch, effectiveChunkSize, cancellationToken);

        await PromoteStagedBatchAsync(newBatchId, cancellationToken);

        if (purgeSupersededImmediately)
        {
            await PurgeNonActiveBatchesAsync(newBatchId, cancellationToken);
        }

        return newBatchId;
    }

    public async Task<int> StageBatchInChunksAsync(
        StockReportBatch batch,
        int chunkSize = DefaultChunkSize,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(batch);
        int effectiveChunkSize = Math.Max(1, chunkSize);

        await using PlannerDbContext dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);

        StockReportBatchEntity batchEntity = new()
        {
            SourceFileName = batch.SourceFileName,
            SheetName = batch.SheetName,
            ImportedAtUtc = batch.ImportedAtUtc,
            LifecycleStatus = StockLifecycleStatus.Staging
        };

        dbContext.StockReportBatches.Add(batchEntity);
        await dbContext.SaveChangesAsync(cancellationToken);
        int newBatchId = batchEntity.Id;
        dbContext.ChangeTracker.Clear();

        if (batch.Items.Count > 0)
        {
            dbContext.ChangeTracker.AutoDetectChangesEnabled = false;
            try
            {
                foreach (StockReportItem[] chunk in batch.Items.Chunk(effectiveChunkSize))
                {
                    List<StockReportItemEntity> chunkEntities = new(chunk.Length);
                    foreach (StockReportItem item in chunk)
                    {
                        chunkEntities.Add(ToEntity(item, newBatchId));
                    }

                    dbContext.StockReportItems.AddRange(chunkEntities);
                    await dbContext.SaveChangesAsync(cancellationToken);
                    dbContext.ChangeTracker.Clear();
                }
            }
            finally
            {
                dbContext.ChangeTracker.AutoDetectChangesEnabled = true;
            }
        }

        return newBatchId;
    }

    public async Task PromoteStagedBatchAsync(int stagedBatchId, CancellationToken cancellationToken = default)
    {
        await using PlannerDbContext dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        await using IDbContextTransaction transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        await dbContext.StockReportItems
            .Where(i => i.BatchId != stagedBatchId && i.LifecycleStatus == StockLifecycleStatus.Active)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(i => i.LifecycleStatus, StockLifecycleStatus.Superseded),
                cancellationToken);

        await dbContext.StockReportBatches
            .Where(b => b.Id != stagedBatchId && b.LifecycleStatus == StockLifecycleStatus.Active)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(b => b.LifecycleStatus, StockLifecycleStatus.Superseded),
                cancellationToken);

        await dbContext.StockReportItems
            .Where(i => i.BatchId == stagedBatchId)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(i => i.LifecycleStatus, StockLifecycleStatus.Active),
                cancellationToken);

        await dbContext.StockReportBatches
            .Where(b => b.Id == stagedBatchId)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(b => b.LifecycleStatus, StockLifecycleStatus.Active),
                cancellationToken);

        foreach (IStockPromotionParticipant participant in promotionParticipants)
        {
            await participant.OnStockPromotedAsync(dbContext, stagedBatchId, cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
    }

    public async Task<int> PurgeNonActiveBatchesAsync(
        int? excludeBatchId = null,
        CancellationToken cancellationToken = default)
    {
        await using PlannerDbContext dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);

        IQueryable<StockReportBatchEntity> query = dbContext.StockReportBatches
            .Where(b => b.LifecycleStatus == StockLifecycleStatus.Superseded ||
                        b.LifecycleStatus == StockLifecycleStatus.Staging);

        if (excludeBatchId.HasValue)
        {
            int excludedId = excludeBatchId.Value;
            query = query.Where(b => b.Id != excludedId);
        }

        return await query.ExecuteDeleteAsync(cancellationToken);
    }

    public async Task<StockReportBatch?> GetCurrentAsync(CancellationToken cancellationToken = default)
    {
        await using PlannerDbContext dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);

        StockReportBatchEntity? batchEntity = await FindActiveBatchAsync(dbContext, cancellationToken);
        if (batchEntity is null)
        {
            return null;
        }

        List<StockReportItemEntity> itemEntities = await ActiveItems(dbContext, batchEntity.Id)
            .OrderBy(i => i.SourceRowNumber)
            .ThenBy(i => i.Id)
            .ToListAsync(cancellationToken);

        List<StockReportItem> items = itemEntities.Select(ToDomain).ToList();

        return new StockReportBatch(
            batchEntity.SourceFileName,
            batchEntity.SheetName,
            batchEntity.ImportedAtUtc,
            items,
            batchEntity.LifecycleStatus);
    }

    public async Task<StockReportSummary?> GetCurrentSummaryAsync(CancellationToken cancellationToken = default)
    {
        await using PlannerDbContext dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);

        StockReportBatchEntity? batchEntity = await FindActiveBatchAsync(dbContext, cancellationToken);
        if (batchEntity is null)
        {
            return null;
        }

        var amounts = await ActiveItems(dbContext, batchEntity.Id)
            .Select(i => new { i.TotalStockQuantity, i.TotalStockValue })
            .ToListAsync(cancellationToken);

        return new StockReportSummary(
            batchEntity.SourceFileName,
            batchEntity.SheetName,
            batchEntity.ImportedAtUtc,
            amounts.Count,
            amounts.Sum(a => a.TotalStockQuantity ?? 0m),
            amounts.Sum(a => a.TotalStockValue ?? 0m));
    }

    public async Task<StockReportItemsPage> GetCurrentItemsPageAsync(
        string? search,
        int? page,
        int? pageSize,
        CancellationToken cancellationToken = default)
    {
        (int normalizedPage, int normalizedSize) = StockReportItemsPage.Normalize(page, pageSize);

        await using PlannerDbContext dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);

        StockReportBatchEntity? batchEntity = await FindActiveBatchAsync(dbContext, cancellationToken);
        if (batchEntity is null)
        {
            return new StockReportItemsPage([], 0, normalizedPage, normalizedSize);
        }

        IQueryable<StockReportItemEntity> items = ActiveItems(dbContext, batchEntity.Id);
        if (!string.IsNullOrWhiteSpace(search))
        {
            string q = search.Trim();
            items = items.Where(i =>
                i.MaterialDocumentNumber.Contains(q) ||
                i.MaterialDocumentItem.Contains(q) ||
                i.MaterialNumber.Contains(q) ||
                i.MaterialDescription.Contains(q) ||
                i.MaterialDocumentYear.ToString().Contains(q) ||
                (i.WbsElement != null && i.WbsElement.Contains(q)) ||
                (i.BatchNumber != null && i.BatchNumber.Contains(q)) ||
                (i.PurchaseOrder != null && i.PurchaseOrder.Contains(q)) ||
                (i.VendorName != null && i.VendorName.Contains(q)));
        }

        int totalCount = await items.CountAsync(cancellationToken);
        int lastPage = Math.Max(1, (totalCount + normalizedSize - 1) / normalizedSize);
        normalizedPage = Math.Min(normalizedPage, lastPage);

        List<StockReportItemEntity> pageEntities = await items
            .OrderBy(i => i.SourceRowNumber)
            .ThenBy(i => i.Id)
            .Skip((normalizedPage - 1) * normalizedSize)
            .Take(normalizedSize)
            .ToListAsync(cancellationToken);

        return new StockReportItemsPage(
            pageEntities.Select(ToDomain).ToList(),
            totalCount,
            normalizedPage,
            normalizedSize);
    }

    public async Task ClearAsync(CancellationToken cancellationToken = default)
    {
        await using PlannerDbContext dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);

        await dbContext.StockReportBatches.ExecuteDeleteAsync(cancellationToken);
    }

    private static Task<StockReportBatchEntity?> FindActiveBatchAsync(
        PlannerDbContext dbContext,
        CancellationToken cancellationToken)
    {
        return dbContext.StockReportBatches
            .AsNoTracking()
            .Where(b => b.LifecycleStatus == StockLifecycleStatus.Active)
            .OrderByDescending(b => b.Id)
            .FirstOrDefaultAsync(cancellationToken);
    }

    private static IQueryable<StockReportItemEntity> ActiveItems(PlannerDbContext dbContext, int batchId)
    {
        return dbContext.StockReportItems
            .AsNoTracking()
            .Where(i => i.BatchId == batchId && i.LifecycleStatus == StockLifecycleStatus.Active);
    }

    private static StockReportItemEntity ToEntity(StockReportItem item, int batchId)
    {
        return new StockReportItemEntity
        {
            BatchId = batchId,
            SourceRowNumber = item.SourceRowNumber,
            MaterialDocumentNumber = item.MaterialDocumentNumber,
            MaterialDocumentItem = item.MaterialDocumentItem,
            MaterialDocumentYear = item.MaterialDocumentYear,
            WbsElement = item.WbsElement,
            BatchNumber = item.BatchNumber,
            MaterialNumber = item.MaterialNumber,
            MaterialDescription = item.MaterialDescription,
            StorageLocation = item.StorageLocation,
            MovementType = item.MovementType,
            TotalStockQuantity = item.TotalStockQuantity,
            BaseUnitOfMeasure = item.BaseUnitOfMeasure,
            TotalStockValue = item.TotalStockValue,
            LocalCurrency = item.LocalCurrency,
            SpecialStockIndicator = item.SpecialStockIndicator,
            CrossPlantMaterialStatus = item.CrossPlantMaterialStatus,
            PlantSpecificMaterialStatus = item.PlantSpecificMaterialStatus,
            ClientLevelDeletionFlag = item.ClientLevelDeletionFlag,
            PlantLevelDeletionFlag = item.PlantLevelDeletionFlag,
            StockCreationDate = item.StockCreationDate,
            StockType = item.StockType,
            StockTypeDescription = item.StockTypeDescription,
            PurchaseOrder = item.PurchaseOrder,
            PurchaseOrderItem = item.PurchaseOrderItem,
            PurchaseRequisition = item.PurchaseRequisition,
            PurchaseRequisitionItem = item.PurchaseRequisitionItem,
            GoodsReceiptDate = item.GoodsReceiptDate,
            Vendor = item.Vendor,
            VendorName = item.VendorName,
            LifecycleStatus = StockLifecycleStatus.Staging
        };
    }

    private static StockReportItem ToDomain(StockReportItemEntity entity)
    {
        return new StockReportItem(
            entity.SourceRowNumber,
            entity.MaterialDocumentNumber,
            entity.MaterialDocumentItem,
            entity.MaterialDocumentYear,
            entity.MaterialNumber,
            entity.MaterialDescription,
            entity.TotalStockQuantity ?? 0m,
            entity.TotalStockValue ?? 0m,
            entity.LifecycleStatus)
        {
            WbsElement = entity.WbsElement,
            BatchNumber = entity.BatchNumber,
            StorageLocation = entity.StorageLocation,
            MovementType = entity.MovementType,
            BaseUnitOfMeasure = entity.BaseUnitOfMeasure,
            LocalCurrency = entity.LocalCurrency,
            SpecialStockIndicator = entity.SpecialStockIndicator,
            CrossPlantMaterialStatus = entity.CrossPlantMaterialStatus,
            PlantSpecificMaterialStatus = entity.PlantSpecificMaterialStatus,
            ClientLevelDeletionFlag = entity.ClientLevelDeletionFlag,
            PlantLevelDeletionFlag = entity.PlantLevelDeletionFlag,
            StockCreationDate = entity.StockCreationDate,
            StockType = entity.StockType,
            StockTypeDescription = entity.StockTypeDescription,
            PurchaseOrder = entity.PurchaseOrder,
            PurchaseOrderItem = entity.PurchaseOrderItem,
            PurchaseRequisition = entity.PurchaseRequisition,
            PurchaseRequisitionItem = entity.PurchaseRequisitionItem,
            GoodsReceiptDate = entity.GoodsReceiptDate,
            Vendor = entity.Vendor,
            VendorName = entity.VendorName
        };
    }
}
