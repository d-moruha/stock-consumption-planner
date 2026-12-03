# Stock Consumption Planner

Stock Consumption Planner creates consumption plans from current stock reported by SAP. A planner imports an SAP stock report, creates a consumption plan for a stock row and a target month, and groups the report's WBS elements on a hierarchy. The stock report is a custom SAP transaction based on MB51 material movement documents. The app also imports an SAP MB51 material document list.

It is an ASP.NET Core Blazor Server app on .NET 10. Excel workbooks are read with DocumentFormat.OpenXml, which the build restores. Stock is stored in SQLite by default, or in PostgreSQL. Ukrainian is the default language, and English can be selected. See [Localization](docs/solution.md#localization-localizationmode).

Clone this repository and build it, or run the Docker image under [Build and run](#build-and-run).

## Getting started

### Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0), to build and run from source.
- [Docker](https://docs.docker.com/get-docker/), to run the container.
- [Google Chrome](https://www.google.com/chrome/), for the end-to-end and performance tests.
- [Microsoft Edge](https://www.microsoft.com/edge), optional, for the Edge channel of the end-to-end tests.

### Build and run

```bash
git clone https://github.com/d-moruha/stock-consumption-planner.git
cd stock-consumption-planner
dotnet build StockConsumptionPlanner.slnx
dotnet run --project src/StockConsumptionPlanner.App --launch-profile http
```

The `http` launch profile listens on `http://localhost:5248`. The `https` profile (`--launch-profile https`) listens on `https://localhost:7071` and `http://localhost:5248`.

The build treats compiler warnings as errors.

On startup the app creates the database schema with `EnsureCreated`. A database created by an older build must be deleted once so the new tables are created. Providers, connection strings, and that reset are in [Persistence](docs/solution.md#persistence-configuration-sqlite--postgres).

#### Docker

Single-container deployment with a persistent SQLite volume (`sqlite_data` mounted at `/app/data`):

```bash
docker compose up --build
```

With PostgreSQL (`postgres` profile):

```bash
PERSISTENCE_PROVIDER=Postgres docker compose --profile postgres up --build
```

The application listens on `http://localhost:8080`.

### Tests

`StockConsumptionPlanner.slnx` includes three test projects. `dotnet test StockConsumptionPlanner.slnx` runs all of them, including the browser tests.

#### Unit and integration tests

`tests/StockConsumptionPlanner.Tests` is an xUnit project. The cases are grouped under `Features/StockReport/`, `Features/ConsumptionPlans/`, `Features/WbsHierarchy/`, `Features/MaterialDocuments/`, and `Features/FeatureConfiguration/`.

```bash
dotnet test tests/StockConsumptionPlanner.Tests
```

#### End-to-end tests

`tests/StockConsumptionPlanner.E2E` drives the Blazor UI in Google Chrome and Microsoft Edge with Playwright. The stock workbook is written by `tools/StockReportGenerator` with its default Ukrainian column headers. The functional import test uploads that file, opens the column-mapping dialog, clears the suggestion, maps each required field, and imports. The plan test then creates, updates, and deletes a consumption plan for one imported stock row. `tools/Mb51WorkbookGenerator` writes MB51 workbooks, and both tools share `tools/WorkbookGenerator.Shared`.

Edge is included when `microsoft-edge` is installed (`/usr/bin/microsoft-edge`, `/usr/bin/microsoft-edge-stable`, or `/opt/microsoft/msedge/msedge`). Otherwise the end-to-end project still runs in Chrome.

The app under test is the local site, started by the suite on `127.0.0.1` with a temporary SQLite database and English UI text. Install Chrome (and Edge, when you want that channel) before running.

```bash
dotnet test tests/StockConsumptionPlanner.E2E
```

#### Performance tests

`tests/StockConsumptionPlanner.Performance` times the same import and plan flows in one Chrome session. It prints `PERFORMANCE` lines with the measured time and the budget. It is a separate test project, so a slow run cannot fail the end-to-end project.

```bash
dotnet test tests/StockConsumptionPlanner.Performance
```

GitHub Actions runs the unit and integration tests, then the end-to-end project on Chrome. The performance project is not part of that workflow.

## Documentation

- [MB51 and the stock report](docs/mb51.md) — material movement documents, current stock, and how a plan meets a stock row.
- [Stock report fields](docs/sap-stock-report-fields.md) — columns of the SAP stock report, and the WBS element format. A WBS id is at most 24 characters, which is one required detail block and at most one more.
- [WBS hierarchy](docs/wbs-hierarchy.md) — the tree, exact mappings, and segment rules.
- [Consumption plans](docs/consumption-plans.md) — plan rules and settings.
- [Feature configuration](docs/feature-configuration.md) — the settings page: how a consumption plan is checked for fulfillment against MB51 documents, which movement types count, and strict or WBS-hierarchy matching.
- [Solution, configuration, and API](docs/solution.md) — projects, persistence, localization, HTTP endpoints, and the stock-report test data generator.

## Contribute

Report a bug or suggest a change in the [issue tracker](https://github.com/d-moruha/stock-consumption-planner/issues). Send changes as a pull request to `main`.

This repository has no license file, contributor agreement, or code of conduct.

Build the solution and run the unit and integration tests before opening a pull request. Run the end-to-end tests when you change the UI. Commit messages in this repository follow [Conventional Commits](https://www.conventionalcommits.org/en/v1.0.0/): a type such as `feat` or `fix`, an optional scope, and a short description.
