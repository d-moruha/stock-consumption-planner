# Feature configuration

The `/feature-configuration` page holds settings that change how the planner's features work. Settings are stored in the database, so they apply to every user and survive restarts.

## Consumption plan fulfillment

A consumption plan is checked against every qualifying [material document item](mb51.md) (MB51). An item qualifies when it has:

- a selected movement type (SAP `BWART`),
- the plan's material number and batch,
- a matching WBS element (see [WBS matching](#wbs-matching)),
- a document date (`BLDAT`) in the plan's target month and year.

The matched quantity is the sum of the absolute quantities of all qualifying items. Quantities are taken as absolute values because MB51 records some movements, such as goods issues, as negative. The posting date is not used. A plan with no batch matches only items with no batch.

A plan tracks consumption in its own month only, so its status depends on whether that month is closed:

- **In progress:** until the closing day, which is day 15 of the month after the plan month by default, inclusive, in the business time zone (`ConsumptionPlans:TimeZoneId`).
- **Fulfilled:** after the closing day, when the matched quantity is at least the planned quantity.
- **Not fulfilled:** after the closing day, when the matched quantity is less than the planned quantity.

The fulfillment percentage is the matched quantity divided by the planned quantity, rounded to one decimal place. It can be above 100%.

- **Input:** the movement types, the WBS matching mode, and the closing day.
- **Result:** the stored settings. Each new plan copies them into its [fulfillment rule](consumption-plans.md#fulfillment).

Rules:

- **Saving:** changes are kept on the page until Save. Discard changes restores the stored settings.
- **Existing plans:** each plan keeps the rule that applied when it was created. A change on this page applies only to plans created afterwards.
- **Concurrency:** every save carries the configuration revision. A stale revision returns `StaleVersion`, and the page reloads the stored settings.

### Month closing

- **Closing day:** the day of the month after the plan month on which the plan month closes, from 1 to 28. The default is 15.
- **Why:** documents for a month can still be posted in the first days of the next month. After the closing day no more documents for the previous month are expected, so the month can be completed.
- **Stored with the plan:** a new plan copies the closing day into its fulfillment rule. Changing it here does not move the closing date of existing plans.

### Movement types

- **Choices:** the page lists every movement type found in the imported MB51 material documents, plus every selected type. The text shown is the movement type text used by most of its items.
- **Adding:** a movement type that no imported item uses yet can be added by code. It is listed as "Not in imported documents".
- **Format:** a movement type is 1–3 letters or digits, such as `261`. Codes are trimmed and stored upper-case. An imported movement type that does not follow this format is listed but cannot be selected.
- **Default:** no movement type is selected, so no plan can be fulfilled until types are chosen.
- **Limit:** at most 200 movement types.

### WBS matching

- **Same WBS element (strict, default):** the item's WBS element must equal the plan's. A plan without a WBS element matches only items without one.
- **Same WBS hierarchy nodes down to level N (1–5):** the item's WBS element must resolve, on the [WBS hierarchy](wbs-hierarchy.md), to the same node as the plan's on every level from 1 to N. The plan's path is stored with the plan when it is created. The item's WBS element is resolved on the hierarchy as it is now. If either path is shorter than N, both paths must still be equal. An item whose WBS element is not on the hierarchy does not match.
- **Fallback:** when the plan's WBS element is not on the hierarchy at creation, its rule compares WBS elements strictly.

The HTTP endpoints are listed under [API Endpoints](solution.md#api-endpoints).
