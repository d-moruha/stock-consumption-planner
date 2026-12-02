using StockConsumptionPlanner.App.Components;
using StockConsumptionPlanner.App.Features.ConsumptionPlans;
using StockConsumptionPlanner.App.Features.FeatureConfiguration;
using StockConsumptionPlanner.App.Features.MaterialDocuments;
using StockConsumptionPlanner.App.Features.StockReport;
using StockConsumptionPlanner.App.Features.WbsHierarchy;
using StockConsumptionPlanner.App.Localization;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

builder.Services.AddPlannerLocalization();
builder.Services.AddStockReportFeature(builder.Configuration);
builder.Services.AddConsumptionPlansFeature(builder.Configuration);
builder.Services.AddMaterialDocumentsFeature();
builder.Services.AddWbsHierarchyFeature(builder.Configuration);
builder.Services.AddFeatureConfigurationFeature();

WebApplication app = builder.Build();
app.Services.GetRequiredService<PlannerLocalizationOptions>();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

app.UsePlannerRequestLocalization();
app.UseAntiforgery();

app.MapGet("/healthz", (StockReportPersistenceOptions persistenceOptions) =>
    Results.Ok(new
    {
        status = "Healthy",
        service = "StockConsumptionPlanner.App",
        persistenceProvider = persistenceOptions.Provider,
        timestampUtc = DateTimeOffset.UtcNow
    }));

app.MapCultureEndpoint();
app.MapStockReportEndpoints();
app.MapConsumptionPlanEndpoints();
app.MapMaterialDocumentEndpoints();
app.MapWbsHierarchyEndpoints();
app.MapFeatureConfigurationEndpoints();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();

public partial class Program
{
}
