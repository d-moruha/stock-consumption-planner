# Feature configuration

The `/feature-configuration` page holds settings that change how the planner's features work. Settings are stored in the database, so they apply to every user and survive restarts.

## Consumption plan fulfillment movement types

Choose which movement types (SAP `BWART`) of [material document items](mb51.md) count toward consumption plan fulfillment. Items with other movement types are not counted.

- **Input:** a set of movement types.
- **Result:** the stored selection, shown with each movement type's text and the number of imported material document items that use it.

Rules:

- **Choices:** the page lists every movement type found in the imported MB51 material documents, plus every selected type. The text shown is the movement type text used by most of its items.
- **Adding:** a movement type that no imported item uses yet can be added by code. It is listed as "Not in imported documents".
- **Format:** a movement type is 1–3 letters or digits, such as `261`. Codes are trimmed and stored upper-case. An imported movement type that does not follow this format is listed but cannot be selected.
- **Default:** no movement type is selected.
- **Limit:** at most 200 movement types.
- **Saving:** changes are kept on the page until Save. Discard changes restores the stored selection.
- **Concurrency:** every save carries the configuration revision. A stale revision returns `StaleVersion`, and the page reloads the stored selection.

The HTTP endpoints are listed under [API Endpoints](solution.md#api-endpoints).
