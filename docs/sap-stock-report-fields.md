# Stock report fields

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

The importer stores the WBS element as free text and does not check this template. The column mapping popup checks the preview rows against it and marks values that don't match, but Map and Import still accept them. For the WBS elements the test data generator writes, see [Stock Report Test Data Generator](solution.md#stock-report-test-data-generator).
