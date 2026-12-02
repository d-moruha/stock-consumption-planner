# Consumption plans

**Plan** — a consumption plan for a stock row and a target month (year + month), recording the planned quantity. A plan is linked to stock by the SAP compound key (material document year, number, and item), not by the stock row id, which changes on every import.

**Orphaned plan** — a plan whose stock record is missing from the current (Active) stock report.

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

Stock and plans meet on the material movement document id. The fields on each record are listed under [Data](mb51.md#data).

## Fulfillment

When a plan is created, it stores a fulfillment rule as JSON. The rule records the movement types, the WBS matching, and the closing day set on the [Feature configuration](feature-configuration.md) page at that moment. It also records the stock row's material number, batch, and WBS element and, for hierarchy matching, the WBS hierarchy path down to the configured level.

- **Rule:** the rule never changes after creation. Changing the target month, the quantity, the feature configuration, or the WBS hierarchy leaves it as it was. The planned quantity is not part of the rule; the check always compares against the plan's current planned quantity.
- **Status:** every plan read through the API or the pages is checked against the imported MB51 material documents. It shows the status (In progress until the plan month closes, then Fulfilled or Not fulfilled), the fulfillment percentage, the summed absolute quantity of the matching items against the planned quantity (for example `60% · 3 of 5`), the closing date, and the number of matching items. The matching rules are in [Consumption plan fulfillment](feature-configuration.md#consumption-plan-fulfillment).
- **Without a rule:** a plan stored without a rule shows no fulfillment status.
- **Where:** the planning sheet's plan list and the orphaned plans page show the status and a summary of the rule. The API returns `fulfillmentRule` and `fulfillment` on each plan.

## Consumption Plan Configuration (`ConsumptionPlans`)

| Setting | Default | Meaning |
| --- | --- | --- |
| `EditDaysAfterCreation` | `7` | Days after creation during which a plan can always be changed. |
| `LockDaysBeforeTargetMonth` | `14` | Otherwise, a plan can be changed until this many days before its target month starts. |
| `TimeZoneId` | `Europe/Kyiv` | Time zone in which target months start. |
| `OrphanRetentionMonths` | `6` | Orphaned plans older than this are deleted. |
| `PurgeInterval` | `1.00:00:00` | How often the cleanup job runs; `00:00:00` disables it. |

