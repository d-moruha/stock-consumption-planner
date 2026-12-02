# stock-consumption-planner

Creates consumption plans from current stock reported by SAP.

A planner imports an SAP stock report, creates consumption plans against that stock, and exports the plans for analytical tools.

## Glossary

**Material movement document** — one row of the SAP MB51 report, identified by its document id and carrying a current quantity.

**Current stock** — the quantity recorded on a material movement document in that report.

**Plan** — a consumption plan for a stock row and a target month (year + month), recording the planned quantity. A plan is linked to stock by the SAP compound key (material document year, number, and item), not by the stock row id, which changes on every import.

**Orphaned plan** — a plan whose stock record is missing from the current (Active) stock report.

**WBS hierarchy** — a tree of named nodes, up to 5 levels deep, that planners build to group WBS elements. A root node is level 1.

**Exact mapping** — one WBS element value assigned to one node.

**Segment rule** — a pattern over the WBS template segments (each a value or "any") that assigns every matching WBS element to one node, including elements in later imports.

## Features

### Current stock import

Current stock is imported from an `.xlsx` file. The file is a report from a custom SAP ERP transaction based on MB51 material movement documents. The report includes each material movement document and its current quantity.

- **Input:** the `.xlsx` report.
- **Result:** stock rows that can be planned against, each identified by material movement document id and carrying its current quantity.

### Consumption plans

Plans support create, read, update, and delete. Each plan is related to stock through the material movement document key.

- **Input:** the stock record key, the target month, and the planned quantity.
- **Result:** a stored plan that can be read, updated, and deleted.

Rules:

- **One plan per stock record per month** (unique index on key + target month).
- **Planned quantity** must be greater than zero and no more than the current stock quantity when saved. If a later import lowers the stock below the plan, the plan is kept and flagged as exceeding stock.
- **Create:** allowed for the current month and any future month.
- **Update and delete:** allowed during the first 7 days after the plan was created, or otherwise while more than 14 days remain before the target month starts. Month boundaries use the `Europe/Kyiv` time zone.
- **Changing the target month:** an update may move the plan to another month under the create rule, if the stock record has no plan for that month yet. The creation time is kept, so the edit window follows the new month.
- **Orphaning:** after each stock import, plans without an Active stock record are marked orphaned. Orphaned plans are read-only (they can still be deleted under the rule above) and re-link automatically when their stock record appears in a later import.
- **Cleanup:** a background job deletes plans that have been orphaned for 6 months or more. It runs at startup and then daily.

### WBS hierarchy

Planners build a tree of nodes on the `/wbs-hierarchy` page and assign the WBS elements of the current stock report to it.

- **Input:** nodes (name and parent), exact mappings, and segment rules.
- **Result:** each WBS element of the Active stock resolves to at most one node, shown with that node's path.

Rules:

- **Shape:** any number of root nodes; at most 5 levels. Creating or moving a node that would put any node on level 6 is rejected, and so is moving a node under itself or a descendant.
- **Moving:** the rules of the moved node and its descendants re-inherit from the new place, from the top down. Segments that came from the old parent rule are replaced by the new parent rule's segments (or dropped when the new place has no parent rule). The rules' own segments, including narrowed wildcards, are kept. The move is rejected when an own segment disagrees with the new parent rule, when a moved rule would add nothing to it, or when a moved rule would equal another rule.
- **Names:** required, at most 200 characters, unique among siblings (case-insensitive, trimmed).
- **Delete:** only a node without child nodes, exact mappings, and rules.
- **Resolution:** an exact mapping wins; otherwise the first matching rule in rule order; otherwise the element is unassigned. Values may resolve to a node on any level. Values that do not follow the [WBS element format](#wbs-element-format) are always unassigned and cannot be mapped.
- **Rules:** segments are type, factory, year, object, and the two detail blocks. An empty segment matches any value. Inside a segment, `?` matches one character and `*` matches any number of characters. Each segment must be able to match its template width: type 3, factory 4, year 2, object 5, and each detail block 2 characters (`?` counts as one character, `*` as zero or more). The rule editor flags a segment that does not fit while it is typed, and the API rejects it with `Validation`. A set detail block does not match a value that lacks that block, except `*`, which matches a missing block. A child node's rule keeps every segment its parent rule sets and can fill segments the parent left empty; it cannot change a segment the parent set. A new rule is placed above every rule with fewer filled segments; the order can be changed. The same pattern can exist only once.
- **Mappings** are keyed by the WBS text, so they survive every stock import. A mapped value that is not in the current stock stays listed as "not in stock".
- **Concurrency:** structure and rule changes carry the hierarchy revision; a stale revision returns `StaleVersion` and the page reloads. Renames check the node version. Exact mappings are last-writer-wins.
- **Plans** keep no WBS of their own; they reach it through their Active stock row.

### Plans export

Plans can be exported for further processing by analytical tools.

- **Input:** the plans to export.
- **Result:** an export of those plans.

## Data

Stock and plans meet on one field: the material movement document id.

| Record | Known fields |
| --- | --- |
| Stock | Material movement document key (year, number, item), material, total stock quantity and value on the report date, plus optional SAP attributes (WBS element, batch, purchasing documents, vendor, ...) |
| Plan | Stock key, target year and month, planned quantity, material snapshot, created/updated/orphaned timestamps, version |

## Solution Structure (Vertical Slice Architecture)

- `src/StockConsumptionPlanner.App` — Single runnable ASP.NET Core (.NET 10) project organized by feature slices under `Features/`:
  - `Features/StockReport/InspectStockReport/` — `InspectStockReportEndpoint`, `InspectStockReportHandler` (`DocumentFormat.OpenXml` inspection & Ukrainian/English header auto-suggestion), and inspection DTOs.
  - `Features/StockReport/ImportStockReport/` — `ImportStockReportEndpoint`, `ImportStockReportHandler` (mapped-only row parsing), and import/mapping DTOs.
  - `Features/StockReport/GetCurrentStockReport/` — `GetCurrentStockReportEndpoint` and `CurrentStockReportDto`.
  - `Features/StockReport/Shared/` — `StockReportField`, `StockReportFieldCatalog`, `StockReportBatch` / `StockReportItem` models (`StockLifecycleStatus`), stock entity configurations, `IStockReportRepository` (`EfCoreStockReportRepository`), `IStockPromotionParticipant` (hook that runs inside the import promotion transaction), and `ExcelWorksheetHelper`.
  - `Features/StockReport/StockImportPage.razor` — Co-located Blazor UI page (`/stock-import`).
  - `Features/StockReport/StockReportFeatureExtensions.cs` — `AddStockReportFeature()` (persistence provider selection) and `MapStockReportEndpoints()`.
  - `Features/WbsHierarchy/` — `GetHierarchy/`, `ManageNodes/`, `GetWbsElements/`, `AssignWbsElements/`, `GetRules/`, `ManageRules/`, `PreviewRule/` (endpoint, handler, contracts per slice); `Shared/` (`WbsElementCode` template parsing, `WbsRulePattern`, `WbsTree`, `WbsResolver`, entities, options, errors, read model); Blazor page `WbsHierarchyPage.razor` (`/wbs-hierarchy`) with its tree, node details, rule editor, and dialogs; `AddWbsHierarchyFeature()` and `MapWbsHierarchyEndpoints()`.
  - `Features/ConsumptionPlans/` — `CreatePlan/`, `UpdatePlan/`, `DeletePlan/`, `GetPlans/`, `GetPlanningSheet/` (endpoint, handler, contracts per slice); `ReconcileOrphans/` (orphan marking and re-linking on import); `PurgeOrphans/` (background cleanup); `Shared/` (`ConsumptionPlan` entity, `PlanEditPolicy`, options, errors, read model); Blazor pages `ConsumptionPlansPage.razor` (`/consumption-plans`) and `OrphanedPlansPage.razor` (`/consumption-plans/orphaned`); `AddConsumptionPlansFeature()` and `MapConsumptionPlanEndpoints()`.
- `src/StockConsumptionPlanner.App/Persistence/` — shared `PlannerDbContext` (each feature contributes `IEntityTypeConfiguration` classes) and the startup schema initializer (`EnsureCreated`).
- `tests/StockConsumptionPlanner.Tests` — xUnit unit and integration tests organized under `Features/StockReport/`, `Features/ConsumptionPlans/`, and `Features/WbsHierarchy/`.
- `tests/StockConsumptionPlanner.E2E` — Playwright end-to-end tests for Chrome and Edge. See [End-to-end tests](#end-to-end-tests).
- `tests/StockConsumptionPlanner.Performance` — Playwright timing checks for those same flows, in a separate project so they are not part of the end-to-end run.
- `tools/StockReportGenerator` — Console tool that writes synthetic stock report `.xlsx` files for testing (see [Stock Report Test Data Generator](#stock-report-test-data-generator)).

## Persistence Configuration (`Sqlite` | `Postgres`)

Persistence is configured via `Persistence:Provider` in `appsettings.json` or environment variables:

- **Single deployment unit (Default — `Sqlite`)**:
  - `Persistence:Provider`: `"Sqlite"`
  - `ConnectionStrings:Sqlite`: `"Data Source=data/stock-consumption-planner.db"`
- **Multi-instance / PostgreSQL deployment (`Postgres`)**:
  - `Persistence:Provider`: `"Postgres"`
  - `ConnectionStrings:Postgres`: `"Host=postgres;Port=5432;Database=stock_planner;Username=postgres;Password=postgres"`

The schema is created on startup with `EnsureCreated`, which does nothing if any table already exists. A database created by an older build (before consumption plans, the WBS hierarchy, or the further-detail column on WBS rules) must be deleted once — the SQLite `.db` file or the `sqlite_data` / `postgres_data` Docker volumes — so it is recreated with the new tables.

## Localization (`Localization:Mode`)

| Value | Behavior |
| --- | --- |
| `Multilingual` (default) | The language dropdown is shown. Ukrainian is the default, and English can be selected. |
| `English` | The app is English only. The language dropdown is hidden, and a culture cookie is ignored. |
| `Ukrainian` | The app is Ukrainian only. The language dropdown is hidden, and a culture cookie is ignored. |

Set `Localization:Mode` in `appsettings.json` or with the `Localization__Mode` environment variable.

## Consumption Plan Configuration (`ConsumptionPlans`)

| Setting | Default | Meaning |
| --- | --- | --- |
| `EditDaysAfterCreation` | `7` | Days after creation during which a plan can always be changed. |
| `LockDaysBeforeTargetMonth` | `14` | Otherwise, a plan can be changed until this many days before its target month starts. |
| `TimeZoneId` | `Europe/Kyiv` | Time zone in which target months start. |
| `OrphanRetentionMonths` | `6` | Orphaned plans older than this are deleted. |
| `PurgeInterval` | `1.00:00:00` | How often the cleanup job runs; `00:00:00` disables it. |

## WBS Hierarchy Configuration (`WbsHierarchy`)

| Setting | Default | Meaning |
| --- | --- | --- |
| `NoYearValue` | empty | The two-digit year segment that means "no year". Empty means no value is treated as "no year", and the year is shown as stored. |

## Stock Report Fields

Columns of the SAP stock report (a custom MB51-based transaction), in export order. Headers are matched in Ukrainian or English, including SAP-truncated and abbreviated forms. Required columns must be mapped to import; optional columns may stay unmapped. Text values keep leading zeros; decimals accept `.` and `,` separators; dates accept Excel dates and `dd.MM.yyyy`; flags accept `X` or blank.

| Field Key | Ukrainian header | SAP field | Type | Required |
|---|---|---|---|---|
| `MaterialDocumentNumber` | Документ матеріалу | `MBLNR` | `string` | yes |
| `MaterialDocumentItem` | Позиція у док.мат | `ZEILE` | `string` | yes |
| `MaterialDocumentYear` | Рік документа матер. | `MJAHR` | `int` | yes |
| `WbsElement` | Елемент ієрарх.стр.робіт | `PS_PSP_PNR / MAT_PSPNR` | `string` |  |
| `BatchNumber` | Партія | `CHARG` | `string` |  |
| `MaterialNumber` | Матеріал | `MATNR` | `string` | yes |
| `MaterialDescription` | Опис матеріалу | `MAKTX` | `string` | yes |
| `StorageLocation` | Місце збереження | `LGORT` | `string` |  |
| `MovementType` | Тип руху | `BWART` | `string` |  |
| `TotalStockQuantity` | Загальний запас | `LBKUM` | `decimal` | yes |
| `BaseUnitOfMeasure` | Базис.один.виміру | `MEINS` | `string` |  |
| `TotalStockValue` | Загальна вартість | `SALK3` | `decimal` | yes |
| `LocalCurrency` | Внутрішня валюта | `WAERS` | `string` |  |
| `SpecialStockIndicator` | Особливий запас | `SOBKZ` | `string` |  |
| `CrossPlantMaterialStatus` | Ст.мат.для кіл.зав | `MARA-MSTAE` | `string` |  |
| `PlantSpecificMaterialStatus` | Ст.мат.віднос.заводу | `MARC-MMSTA` | `string` |  |
| `ClientLevelDeletionFlag` | МВ на рівні мандата | `MARA-LVORM` | `bool` |  |
| `PlantLevelDeletionFlag` | МВ на рівні заводу | `MARC-LVORM` | `bool` |  |
| `StockCreationDate` | Дата утворення запасу | `custom` | `date` |  |
| `StockType` | Тип запасу | `INSMK` (`F`/`X`/`S`, plus `T` in transit) | `string` |  |
| `StockTypeDescription` | Опис типу запасу | `stock type text` | `string` |  |
| `PurchaseOrder` | Документ закупівлі | `EBELN` | `string` |  |
| `PurchaseOrderItem` | Позиція | `EBELP` | `string` |  |
| `PurchaseRequisition` | Заявка на купівлю | `BANFN` | `string` |  |
| `PurchaseRequisitionItem` | Позиція заявки | `BNFPO` | `string` |  |
| `GoodsReceiptDate` | Дата надходж.товарів від постачальника | `custom` | `date` |  |
| `Vendor` | Постачальник | `LIFNR` | `string` |  |
| `VendorName` | Ім\`я постачальника | `LFA1-NAME1` | `string` |  |

### WBS element format

WBS elements follow the project coding mask `TTT-XXXX-00-XXXXX.00`, with one optional extra `.00`. SAP stores the external id in at most 24 characters; the mask is configured in transaction OPSK. This mask is 17 characters before the detail blocks, so one block is 20 characters and two blocks are 23. A third block would be 26 and is not a valid id. Examples: `PMO-UA10-25-D0100.02` and `PMO-UA10-25-D0100.02.01`. `T` is a letter, `X` is a letter or digit, and `0` is a digit.

| Segment | Meaning |
| --- | --- |
| `TTT` | WBS type. See the main-factory type codes below. |
| `XXXX` | SAP factory: the main factory or another factory. The main factory provides services to the other factories, so main-factory departments can have WBS elements with another factory's code. |
| `00` | WBS element year, 2 digits. One specific value means "no year"; that value is not documented yet. |
| `XXXXX` | Main object of the work. When `XXXX` is the main factory, it identifies a department or another significant work object. |
| `.00` | Detail blocks that further clarify the work object. One required block and one optional block, 2 digits each. |

Main-factory WBS type codes:

| Type | Meaning |
| --- | --- |
| `ITI` | Main-factory software or computer system purchases made by another (service) factory. |
| `PMO` | Services the main factory provides to other factories. This is the main type. |
| `PRI` | Investment projects in the main factory's scope of work: equipment repair or the purchase of new equipment. |
| `PSO` | Legacy WBS elements for main-factory work whose details are not yet determined. |

Type codes used by other factories are not documented.

The importer stores the WBS element as free text and does not check this template. The column mapping popup checks the preview rows against it and marks values that don't match, but Map and Import still accept them. For the WBS elements the test data generator writes, see [Stock Report Test Data Generator](#stock-report-test-data-generator).

## API Endpoints

- `POST /api/stock-reports/inspect` — Inspects an uploaded `.xlsx` file, returns worksheet names, detected columns with sample values, and heuristic Ukrainian/English column mapping suggestions.
- `POST /api/stock-reports/import` — Parses the mapped columns (all required fields must be mapped) starting from `DataStartRowNumber`, ignores all unmapped columns, stores the current batch in `IStockReportRepository`, and returns summary metrics and row-level errors.
- `GET /api/stock-reports/current` — Returns the currently stored stock report batch and summary totals.
- `GET /api/consumption-plans?year=&month=&status=all|linked|orphaned&search=&page=&pageSize=` — Lists plans with current stock quantity, orphan state, purge date, and `editableUntilUtc`.
- `GET /api/consumption-plans/{id}` — Returns one plan.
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
- `GET /healthz` — Returns service health and active persistence provider (`Sqlite` by default, or `Postgres`).

## Stock Report Test Data Generator

`tools/StockReportGenerator` writes a synthetic stock report `.xlsx` with every column from [Stock Report Fields](#stock-report-fields), so the import can be tried without a real SAP export. The headers are in row 1 and the data starts in row 2. A normal run writes the Ukrainian SAP column names, and `/api/stock-reports/inspect` maps every column automatically. `--headers en` writes the English column names.

```bash
dotnet run --project tools/StockReportGenerator -- --rows 2000 --output ./artifacts/stock-2000.xlsx --seed 42
```

| Argument | Required | Default | Meaning |
| --- | --- | --- | --- |
| `--rows <count>` | yes | | Number of stock rows, at least `1`. |
| `--output <file.xlsx>` | yes | | Output file; missing folders are created. |
| `--seed <int>` | | random | The same seed and arguments produce a byte-identical file. |
| `--headers en\|uk` | | `uk` | `uk` writes the Ukrainian SAP column names. `en` writes English names. |
| `--sheet <name>` | | `Stock` | Worksheet name (at most 31 characters). |

Generated values:

| Field | Format | Example |
| --- | --- | --- |
| `MaterialDocumentNumber` | 10 digits | `0049001234` |
| `MaterialDocumentItem` | 4 digits, `0001`–`9999` | `0007` |
| `MaterialDocumentYear` | `2020`–`2026` | `2026` |
| `MaterialNumber` | 7 characters, digits only | `0451207` |
| `BatchNumber` | `yyMMdd/NNN`: the goods receipt date as 6 digits (2-digit year, month, day, each zero-padded), then the 3-digit batch number of that date, counting `001`, `002`, `003`, … (after `999` it starts again at `001`) | `261129/001` is the first batch received on 29.11.2026 |
| `StockCreationDate`, `GoodsReceiptDate` | `dd.MM.yyyy`, a day in the document year | `29.11.2026` |
| `WbsElement` | The [WBS element template](#wbs-element-format), only for special stock `Q` (see below) | `PMO-UA20-25-D0100.02.01` |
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

## End-to-end tests

`tests/StockConsumptionPlanner.E2E` drives the Blazor UI in Google Chrome and Microsoft Edge with Playwright. The stock workbook is written by `StockReportGenerator` with its default Ukrainian column headers. The functional import test uploads that file, opens the column-mapping dialog, clears the suggestion, maps each required field, and imports. The plan test then creates, updates, and deletes a consumption plan for one imported stock row.

Edge is included when `microsoft-edge` is installed (`/usr/bin/microsoft-edge`, `/usr/bin/microsoft-edge-stable`, or `/opt/microsoft/msedge/msedge`). Otherwise the end-to-end project still runs in Chrome.

`tests/StockConsumptionPlanner.Performance` times the same import and plan flows in one Chrome session. It prints `PERFORMANCE` lines with the measured time and the budget. It is a separate test project, so a slow run cannot fail the end-to-end project.

The app under test is the local site, started by the suite on `127.0.0.1` with a temporary SQLite database and English UI text. Install Chrome (and Edge, when you want that channel) before running.

```bash
dotnet test tests/StockConsumptionPlanner.E2E
dotnet test tests/StockConsumptionPlanner.Performance
```

GitHub Actions runs the unit and integration tests, then the end-to-end project on Chrome. The performance project is not part of that workflow.

## Running with Docker

Single-container deployment with persistent SQLite volume (`sqlite_data` mounted at `/app/data`):

```bash
docker compose up --build
```

With PostgreSQL (`postgres` profile):

```bash
PERSISTENCE_PROVIDER=Postgres docker compose --profile postgres up --build
```

The application listens on `http://localhost:8080`.
