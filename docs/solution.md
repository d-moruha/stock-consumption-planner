# Solution, configuration, and API

How to build, run, and test the app is in the [README](../README.md).

## Solution Structure (Vertical Slice Architecture)

- `src/StockConsumptionPlanner.App` — Single runnable ASP.NET Core (.NET 10) project organized by feature slices under `Features/`:
  - `Features/StockReport/InspectStockReport/` — `InspectStockReportEndpoint`, `InspectStockReportHandler` (`DocumentFormat.OpenXml` inspection & Ukrainian/English header auto-suggestion), and inspection DTOs.
  - `Features/StockReport/ImportStockReport/` — `ImportStockReportEndpoint`, `ImportStockReportHandler` (mapped-only row parsing), and import/mapping DTOs.
  - `Features/StockReport/GetCurrentStockReport/` — `GetCurrentStockReportEndpoint` and `CurrentStockReportDto`.
  - `Features/StockReport/Shared/` — `StockReportField`, `StockReportFieldCatalog`, `StockReportBatch` / `StockReportItem` models (`StockLifecycleStatus`), stock entity configurations, `IStockReportRepository` (`EfCoreStockReportRepository`), `IStockPromotionParticipant` (hook that runs inside the import promotion transaction).
  - `Features/StockReport/StockImportPage.razor` — Co-located Blazor UI page (`/stock-import`).
  - `Features/StockReport/StockReportFeatureExtensions.cs` — `AddStockReportFeature()` (persistence provider selection) and `MapStockReportEndpoints()`.
  - `Features/Shared/ExcelImport/` — shared Excel import pieces, including `ExcelWorksheetHelper`, used by the stock report and MB51 imports.
  - `Features/MaterialDocuments/` — `InspectMaterialDocuments/` and `ImportMaterialDocuments/` (MB51 `.xlsx` inspect and import); `Shared/` (`Mb51Field`, `Mb51FieldCatalog`, `Mb51Record`, `MaterialDocumentItemEntity`, `IMaterialDocumentRepository` implemented by `EfCoreMaterialDocumentRepository`); Blazor page `MaterialDocumentImportPage.razor` (`/material-documents-import`); `AddMaterialDocumentsFeature()` and `MapMaterialDocumentEndpoints()`.
  - `Features/WbsHierarchy/` — `GetHierarchy/`, `ManageNodes/`, `GetWbsElements/`, `AssignWbsElements/`, `GetRules/`, `ManageRules/`, `PreviewRule/` (endpoint, handler, contracts per slice); `Shared/` (`WbsElementCode` template parsing, `WbsRulePattern`, `WbsTree`, `WbsResolver`, entities, options, errors, read model); Blazor page `WbsHierarchyPage.razor` (`/wbs-hierarchy`) with its tree, node details, rule editor, and dialogs; `AddWbsHierarchyFeature()` and `MapWbsHierarchyEndpoints()`.
  - `Features/FeatureConfiguration/` — `GetFulfillmentConfiguration/`, `SetFulfillmentConfiguration/` (endpoint, handler, contracts per slice); `Shared/` (`MovementTypeCode`, `FulfillmentMovementType` and `FeatureConfigurationSettings` entities, errors, read model); Blazor page `FeatureConfigurationPage.razor` (`/feature-configuration`); `AddFeatureConfigurationFeature()` and `MapFeatureConfigurationEndpoints()`. See [Feature configuration](feature-configuration.md).
  - `Features/ConsumptionPlans/` — `CreatePlan/`, `UpdatePlan/`, `DeletePlan/`, `GetPlans/`, `GetPlanningSheet/` (endpoint, handler, contracts per slice); `ReconcileOrphans/` (orphan marking and re-linking on import); `PurgeOrphans/` (background cleanup); `Fulfillment/` (`PlanFulfillmentRule` stored with each plan, `PlanFulfillmentRuleFactory`, `PlanFulfillmentEvaluator`); `Shared/` (`ConsumptionPlan` entity, `PlanEditPolicy`, options, errors, read model); Blazor pages `ConsumptionPlansPage.razor` (`/consumption-plans`) and `OrphanedPlansPage.razor` (`/consumption-plans/orphaned`), and the `PlanFulfillmentBadge` component; `AddConsumptionPlansFeature()` and `MapConsumptionPlanEndpoints()`.
- `src/StockConsumptionPlanner.App/Persistence/` — shared `PlannerDbContext` (each feature contributes `IEntityTypeConfiguration` classes) and the startup schema initializer (`EnsureCreated`).
- `tests/StockConsumptionPlanner.Tests` — xUnit unit and integration tests organized under `Features/StockReport/`, `Features/ConsumptionPlans/`, `Features/WbsHierarchy/`, `Features/MaterialDocuments/`, and `Features/FeatureConfiguration/`.
- `tests/StockConsumptionPlanner.E2E` — Playwright end-to-end tests for Chrome and Edge. See [End-to-end tests](../README.md#end-to-end-tests).
- `tests/StockConsumptionPlanner.Performance` — Playwright timing checks for those same flows, in a separate project so they are not part of the end-to-end run.
- `tools/WorkbookGenerator.Shared` — Library used by both workbook generators: WBS element values, worksheet name checks, and the Excel package writer.
- `tools/StockReportGenerator` — Console tool that writes a synthetic current-stock workbook (see [Stock Report Test Data Generator](#stock-report-test-data-generator)). The same command still accepts `--format mb51` and writes an MB51 workbook.
- `tools/Mb51WorkbookGenerator` — Console tool that writes a synthetic MB51 workbook. It accepts the same flags as `StockReportGenerator`, including `--format`, `--headers`, `--dates`, and `--with-errors`.

## Persistence Configuration (`Sqlite` | `Postgres`)

Persistence is configured via `Persistence:Provider` in `appsettings.json` or environment variables:

- **Single deployment unit (Default — `Sqlite`)**:
  - `Persistence:Provider`: `"Sqlite"`
  - `ConnectionStrings:Sqlite`: `"Data Source=data/stock-consumption-planner.db"`
- **Multi-instance / PostgreSQL deployment (`Postgres`)**:
  - `Persistence:Provider`: `"Postgres"`
  - `ConnectionStrings:Postgres`: `"Host=postgres;Port=5432;Database=stock_planner;Username=postgres;Password=postgres"`

The schema is created on startup with `EnsureCreated`, which does nothing if any table already exists. A database created by an older build (before consumption plans, the WBS hierarchy, the further-detail column on WBS rules, feature configuration, or the WBS matching settings and the plan fulfillment rule) must be deleted once — the SQLite `.db` file or the `sqlite_data` / `postgres_data` Docker volumes — so it is recreated with the new tables.

## Localization (`Localization:Mode`)

| Value | Behavior |
| --- | --- |
| `Multilingual` (default) | The language dropdown is shown. Ukrainian is the default, and English can be selected. |
| `English` | The app is English only. The language dropdown is hidden, and a culture cookie is ignored. |
| `Ukrainian` | The app is Ukrainian only. The language dropdown is hidden, and a culture cookie is ignored. |

Set `Localization:Mode` in `appsettings.json` or with the `Localization__Mode` environment variable.

## API Endpoints

- `POST /api/stock-reports/inspect` — Inspects an uploaded `.xlsx` file, returns worksheet names, detected columns with sample values, and heuristic Ukrainian/English column mapping suggestions.
- `POST /api/stock-reports/import` — Parses the mapped columns (all required fields must be mapped) starting from `DataStartRowNumber`, ignores all unmapped columns, stores the current batch in `IStockReportRepository`, and returns summary metrics and row-level errors.
- `GET /api/stock-reports/current` — Returns the currently stored stock report batch and summary totals.
- `POST /api/material-documents/inspect` — Inspects an uploaded MB51 `.xlsx` file.
- `POST /api/material-documents/import` — Imports an MB51 `.xlsx` file using the posted column mapping.
- `GET /api/consumption-plans?year=&month=&status=all|linked|orphaned&search=&page=&pageSize=` — Lists plans with current stock quantity, orphan state, purge date, and `editableUntilUtc`.
- `GET /api/consumption-plans/{id}` — Returns one plan.
- Every plan that the consumption plan endpoints return, including those in the planning sheet, carries `fulfillmentRule`, the rule stored when it was created, and `fulfillment` (`{ status: InProgress | Fulfilled | NotFulfilled, matchedDocumentItemCount, matchedQuantity, fulfillmentPercent, closesOn }`). `matchedQuantity` is the sum of the absolute quantities of the matching MB51 items. The status is `InProgress` through `closesOn`; after it, `Fulfilled` when `matchedQuantity` is at least the planned quantity, otherwise `NotFulfilled`. Both are `null` for a plan stored without a rule.
- `GET /api/consumption-plans/planning-sheet?year=&month=&search=&page=&pageSize=` — Returns current stock rows with each row's plan for the month, plus whether new plans are allowed.
- `POST /api/consumption-plans` — Creates a plan `{ materialDocumentYear, materialDocumentNumber, materialDocumentItem, targetYear, targetMonth, plannedQuantity }`.
- `PUT /api/consumption-plans/{id}` — Updates `{ plannedQuantity, version, targetYear?, targetMonth? }`; the target month is optional and moves the plan when given.
- `DELETE /api/consumption-plans/{id}?version=` — Deletes a plan.
- Plan errors are returned as ProblemDetails with a `code` field: 400 `Validation`, 404 `NotFound`, 409 `DuplicatePlan` / `StaleVersion`, 422 `EditPeriodClosed`, `TargetMonthInPast`, `StockNotActive`, `AmbiguousStock`, `QuantityExceedsStock`, `PlanOrphaned`.
- `GET /api/wbs-hierarchy` — Returns the hierarchy revision and every node depth-first, with level, path, version, and mapping, rule, and child counts.
- `POST /api/wbs-hierarchy/nodes` — Creates a node `{ parentId?, name, revision }`.
- `PUT /api/wbs-hierarchy/nodes/{id}` — Renames a node `{ name, version }`.
- `POST /api/wbs-hierarchy/nodes/{id}/move` — Moves a node `{ newParentId?, revision }`; `null` makes it a root.
- `POST /api/wbs-hierarchy/nodes/{id}/reorder` and `POST /api/wbs-hierarchy/nodes/root/reorder` — Reorders the children of a node, or the roots `{ childIds, revision }`.
- `DELETE /api/wbs-hierarchy/nodes/{id}?revision=` — Deletes an empty node.
- `GET /api/wbs-hierarchy/wbs-elements?status=all|assigned|unassigned&resolvedBy=exact|rule&nodeId=&includeDescendants=&type=&factory=&year=&object=&search=&page=&pageSize=` — Lists the distinct WBS elements of the Active stock (plus exactly mapped values that are not in it) with segments, node path, how they were assigned, row count, and stock value, largest value first.
- `PUT /api/wbs-hierarchy/mappings` — Sets exact mappings `{ nodeId, wbsElements }`; `nodeId: null` removes them. At most 1,000 values per call.
- `GET /api/wbs-hierarchy/rules` — Lists rules in order with node path and how many current WBS elements each assigns.
- `POST /api/wbs-hierarchy/rules` and `PUT /api/wbs-hierarchy/rules/{id}` — Create or change a rule `{ nodeId, typeCode?, factory?, year?, workObject?, clarification?, subClarification?, revision, furtherDetails? }`. This coding mask has only two detail blocks, so `furtherDetails` stays empty.
- `DELETE /api/wbs-hierarchy/rules/{id}?revision=` and `POST /api/wbs-hierarchy/rules/reorder` (`{ ruleIds, revision }`) — Delete or reorder rules.
- `GET /api/wbs-hierarchy/rules/preview?nodeId=&typeCode=&factory=&year=&workObject=&clarification=&subClarification=&furtherDetails=` — Counts the current WBS elements a rule would match and how many of them are assigned to another node now.
- WBS hierarchy errors are returned as ProblemDetails with a `code` field: 400 `Validation`, 404 `NotFound`, 409 `DuplicateName` / `DuplicateRule` / `StaleVersion`, 422 `MaxDepthExceeded`, `MoveIntoOwnSubtree`, `NodeNotEmpty`, `OverridesInheritedRule`, `RuleNotExtended`, `AmbiguousInheritedRule`.
- `GET /api/feature-configuration/fulfillment` — Returns the configuration revision, the closing day, and every movement type that imported material documents use or that is selected, with its most common text, document item count, and whether it counts toward consumption plan fulfillment.
- `PUT /api/feature-configuration/fulfillment` — Replaces the fulfillment settings `{ movementTypes, fulfillmentClosingDay, revision }`. Codes are trimmed and upper-cased; each must be 1–3 letters or digits, at most 200 types. `fulfillmentClosingDay` is 1–28 and defaults to 15. New plans copy these settings; existing plans keep theirs.
- Feature configuration errors are returned as ProblemDetails with a `code` field: 400 `Validation`, 409 `StaleVersion`.
- `GET /healthz` — Returns service health and active persistence provider (`Sqlite` by default, or `Postgres`).

## Stock Report Test Data Generator

`tools/StockReportGenerator` writes a synthetic stock report `.xlsx` with every column from [Stock Report Fields](sap-stock-report-fields.md#stock-report-fields), so the import can be tried without a real SAP export. The headers are in row 1 and the data starts in row 2. A normal run writes the Ukrainian SAP column names, and `/api/stock-reports/inspect` maps every column automatically. `--headers en` writes the English column names. Shared generator code lives in `tools/WorkbookGenerator.Shared`.

```bash
dotnet run --project tools/StockReportGenerator -- --rows 2000 --output ./artifacts/stock-2000.xlsx --seed 42
```

| Argument | Required | Default | Meaning |
| --- | --- | --- | --- |
| `--rows <count>` | yes | | Number of data rows, at least `1`. |
| `--output <file.xlsx>` | yes | | Output file; missing folders are created. |
| `--seed <int>` | | random | The same seed and arguments produce a byte-identical file. |
| `--headers en\|uk` | | `uk` | `uk` writes the Ukrainian SAP column names. `en` writes English names. |
| `--sheet <name>` | | `Stock`, or `MB51` when `--format mb51` | Worksheet name (at most 31 characters). |
| `--format stock\|mb51` | | `stock` | `stock` writes the current-stock workbook. `mb51` writes an MB51 workbook. |
| `--dates text\|serial` | | `text` | Date cells for `--format mb51`. `text` is `dd.MM.yyyy`. `serial` is an Excel date number. |
| `--with-errors` | | off | With `--format mb51`, adds a duplicate key, an invalid quantity, and a missing material. |

`tools/Mb51WorkbookGenerator` writes the same MB51 workbook. Omit `--format`, or pass `--format mb51`. `--headers`, `--dates`, and `--with-errors` mean the same thing. The sheet name defaults to `MB51`.

```bash
dotnet run --project tools/Mb51WorkbookGenerator -- --rows 2000 --output ./artifacts/mb51-2000.xlsx --seed 42
```

Generated values:

| Field | Format | Example |
| --- | --- | --- |
| `MaterialDocumentNumber` | 10 digits | `0049001234` |
| `MaterialDocumentItem` | 4 digits, `0001`–`9999` | `0007` |
| `MaterialDocumentYear` | `2020`–`2026` | `2026` |
| `MaterialNumber` | 7 characters, digits only | `0451207` |
| `BatchNumber` | `yyMMdd/NNN`: the goods receipt date as 6 digits (2-digit year, month, day, each zero-padded), then the 3-digit batch number of that date, counting `001`, `002`, `003`, … (after `999` it starts again at `001`) | `261129/001` is the first batch received on 29.11.2026 |
| `StockCreationDate`, `GoodsReceiptDate` | `dd.MM.yyyy`, a day in the document year | `29.11.2026` |
| `WbsElement` | The [WBS element template](sap-stock-report-fields.md#wbs-element-format), only for special stock `Q` (see below) | `PMO-UA20-25-D0100.02.01` |
| `TotalStockQuantity` | `0.001`–`10000`, up to 3 decimals | `125.5` |
| `TotalStockValue` | `0.01`–`1000000`, 2 decimals, currency `UAH` | `48210.75` |
| `PurchaseOrder` / `PurchaseRequisition` | `45` / `37` or `48`, then 8 digits | `4500012345` |
| `PurchaseOrderItem` / `PurchaseRequisitionItem` | 5 digits, multiples of 10 | `00010` |
| `Vendor` | 10 digits | `0000104567` |

WBS elements have 1 or 2 detail blocks (20 or 23 characters). The first block is `01`–`03` and the second, when present, is `00`–`02`. Other generated parts:

- Main-factory work (`ITI`, `PRI`, `PSO`) uses the main factory `UA10` and one of its departments.
- Services to other factories (`PMO`) use another factory's code with a main-factory department.
- Other factories' own work uses another factory's code and work object.
- The year is `20`–`26`, or `00` for "no year".

The other-factory type codes (`OFA`, `OFB`) and the no-year value `00` are placeholders, and the factory, department, and object codes are invented.

Codes and numbers that may start with zeros are written as text cells, so the zeros are kept. The remaining columns are picked from small fixed lists of sample values.

