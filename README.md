# Purchase Approval Plugins

Dataverse (Dynamics 365) plugin assembly for a small purchase approval app built on a custom `sch39_` schema: Purchase Request, Purchase Item, Purchase Approval, Purchase Audit Log, and Purchase Configuration.

Requests move through `Draft → Pending Manager → Pending Finance → Approved / Rejected`. Only IDR currency is supported. Thresholds and the finance approver come from a single `DEFAULT` row in `sch39_purchaseconfiguration`.

This repository contains the server-side plugins only. The model-driven app, tables, and solution packaging live outside this repo.

## Build

Target framework is .NET Framework 4.6.2. Restore NuGet packages first (`Microsoft.CrmSdk.CoreAssemblies` is the only Dataverse dependency).

```
dotnet build PurchaseApproval.Plugins/PurchaseApproval.Plugins.csproj
```

The assembly is strong-named. Register `PurchaseApproval.Plugins.dll` with the Plugin Registration Tool (PRT) or Power Platform Tools, then add the steps listed below.

## Plugins

### Done

- [x] `CalculateLineTotalPlugin` — Purchase Item, Create and Update. Sets `sch39_linetotal` to `sch39_quantity × sch39_unitprice`. On Update, whichever field is missing from `Target` is read from the PreImage.
- [x] `ValidateItemChangesPlugin` — Purchase Item, Create, Update, Delete. Requires the parent request to be in Draft, blocks manual writes to `sch39_linetotal` on Update (strips it on Create), and rejects any currency other than IDR. Update and Delete require a PreImage that includes `sch39_purchaserequest`.
- [x] `RecalculateRequestTotalPlugin` — Purchase Item, Create, Update, Delete (PostOperation). Rolls item line totals up to the parent request's `sch39_totalamount`. Reads the parent from the PreImage and/or PostImage, so moving an item between requests recalculates both. Only runs while the request is Draft.
- [x] `AssignApproversPlugin` — Purchase Request, Create. Sets the requester, manager, finance approver, Draft status, zero total, submitted-on value, and finance-approval flag. Reads policy thresholds and the finance approver from the `DEFAULT` purchase configuration row.

### Planned
- [ ] `GuardRequestPlugin` — Purchase Request, Update and Delete. Draft requests can only be edited by the requester; protected fields (approvers, submitted-on, requires-finance, total, status) are system managed. Status changes outside the approval flow are limited to Submit by the requester; internal transitions from approval processing are checked against the allowed state graph. Only the requester can delete a Draft request.
- [ ] `SubmitPurchaseRequestPlugin` — Purchase Request, Update. Converts a Draft submit into the next status: requires at least one item, computes the total, validates manager/finance approvers (not self, not disabled, manager ≠ finance), stamps submitted-on, and sets Pending Manager or Approved directly when the total is below the manager threshold.
- [ ] `AfterSubmitPlugin` — Purchase Request, Update (PostOperation). Creates the manager approval row when the request moves to Pending Manager, and writes a `Submitted` audit entry with the final status and total.
- [ ] `GuardApprovalPlugin` — Purchase Approval, Create and Delete. Blocks direct creation or deletion of approval records; only the workflow may create them.
- [ ] `ProcessApprovalPlugin` — Purchase Approval, Update. Only the assigned approver can decide on a pending approval, and only `sch39_decision` and `sch39_comment` may change. Reject sets the request to Rejected; manager approval routes to Finance when the request requires finance approval, otherwise sets Approved.
- [ ] `RecordApprovalAuditPlugin` — Purchase Approval, Update (PostOperation). Writes an Approved/Rejected audit entry when a pending decision changes.

## Step registration

Current registrations (all synchronous):

| Plugin | Message | Primary entity | Stage | Order | Filtering attributes | Image |
| --- | --- | --- | --- | --- | --- | --- |
| `ValidateItemChangesPlugin` | Create | `sch39_purchaseitem` | PreOperation | 10 | – | – |
| `ValidateItemChangesPlugin` | Update | `sch39_purchaseitem` | PreOperation | 10 | none | PreImage: `sch39_purchaserequest` |
| `ValidateItemChangesPlugin` | Delete | `sch39_purchaseitem` | PreOperation | 10 | – | PreImage: `sch39_purchaserequest` |
| `CalculateLineTotalPlugin` | Create | `sch39_purchaseitem` | PreOperation | 20 | – | – |
| `CalculateLineTotalPlugin` | Update | `sch39_purchaseitem` | PreOperation | 20 | `sch39_quantity`, `sch39_unitprice` | PreImage: `sch39_quantity`, `sch39_unitprice` |
| `RecalculateRequestTotalPlugin` | Create | `sch39_purchaseitem` | PostOperation | 40 | – | PostImage: `sch39_purchaserequest` |
| `RecalculateRequestTotalPlugin` | Update | `sch39_purchaseitem` | PostOperation | 40 | `sch39_quantity`, `sch39_unitprice`, `sch39_purchaserequest`, `sch39_linetotal` | PreImage + PostImage: `sch39_purchaserequest` |
| `RecalculateRequestTotalPlugin` | Delete | `sch39_purchaseitem` | PostOperation | 40 | – | PreImage: `sch39_purchaserequest` |
| `AssignApproversPlugin` | Create | `sch39_purchaserequest` | PreOperation | 10 | – | – |

Notes:

- Image alias must be `PreImage` (exact match) because the code reads `context.PreEntityImages["PreImage"]`.
- `ValidateItemChangesPlugin` must run before `CalculateLineTotalPlugin` on Create and Update. Validate strips `sch39_linetotal` on Create and rejects it on Update, while Calculate sets it.
- `ValidateItemChangesPlugin` Update must not use filtering attributes; the Draft check has to run for every item change.
- Only list the image attributes the plugin actually reads. The PRT default selects all columns, which adds cost to every operation.
- `RecalculateRequestTotalPlugin` runs at PostOperation because it queries item totals after the change is applied: Create needs the saved item, Delete needs the item gone. Update needs both PreImage and PostImage to catch an item moved to a different request.
- Execution order only ranks steps with the same message, entity, and stage. The 10/20/40 numbers are just spacing (10 validation, 20 calculation, 40 post-operation); 30 would work the same, and the PostOperation steps do not compete with the PreOperation ones.
- Steps for the planned plugins will be added to this table as each one lands.

## Tracing

`PluginBase` writes `ENTER` and `EXIT OK` lines per execution. On a business-rule exception it logs the validation message; on an unexpected exception it logs the full exception plus a dump of the execution context (message, entity, IDs, `Target` attributes with runtime types, images, shared variables), capped at 6 KB.

To see traces in Dataverse, set **Settings → Logging to Plug-in Trace Log** in PRT to **All** (or **Exceptions**), then open **Settings → Plug-in Trace Log**. Turn logging off again when done.
