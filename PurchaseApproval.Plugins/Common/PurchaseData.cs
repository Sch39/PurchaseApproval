using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;
namespace PurchaseApproval.Plugins.Common;

internal sealed class Policy
{
    internal decimal ManagerThreshold, FinanceThreshold;
    internal EntityReference FinanceApprover;
}

internal static class Data
{
    internal static Entity Get(IOrganizationService svc, string table, Guid id, params string[] fields) => svc.Retrieve(table, id, new ColumnSet(fields));
    internal static Policy LoadPolicy(IOrganizationService svc)
    {
        var q = new QueryExpression(Schema.Config)
        {
            ColumnSet = new ColumnSet(PurchaseConfigurationSchema.ManagerThreshold, PurchaseConfigurationSchema.FinanceThreshold, PurchaseConfigurationSchema.FinanceApprover),
            TopCount = 1
        };
        q.Criteria.AddCondition(PurchaseConfigurationSchema.Key, ConditionOperator.Equal, PurchaseConfigurationSchema.DefaultKey);
        
        var rows = svc.RetrieveMultiple(q).Entities;
        Check(rows.Count == 1, "Policy configuration not found or multiple configurations exist.");
        var e = rows[0];
        Check(e.Contains(PurchaseConfigurationSchema.ManagerThreshold) && e.Contains(PurchaseConfigurationSchema.FinanceThreshold) && e.Contains(PurchaseConfigurationSchema.FinanceApprover), "Policy threshold values are missing.");
        var p = new Policy
        {
            ManagerThreshold = e.GetAttributeValue<decimal>(PurchaseConfigurationSchema.ManagerThreshold),
            FinanceThreshold = e.GetAttributeValue<decimal>(PurchaseConfigurationSchema.FinanceThreshold),
            FinanceApprover = e.GetAttributeValue<EntityReference>(PurchaseConfigurationSchema.FinanceApprover)
        };
        Check(p.ManagerThreshold > 0 && p.FinanceThreshold > p.ManagerThreshold, "Invalid policy thresholds.");
        return p;
    }

    internal static EntityReference Manager(IOrganizationService svc, Guid userId)
        => Get(svc, Schema.SystemUser, userId, Schema.ParentSystemUserId).GetAttributeValue<EntityReference>(Schema.ParentSystemUserId);
    internal static void ValidApprover(IOrganizationService svc, EntityReference user, Guid requester, string role)
    {
        Check(user != null && user.LogicalName == Schema.SystemUser && user.Id != requester, role + " approver missing or self-approval attempted.");
        Check(!Get(svc, Schema.SystemUser, user.Id, Schema.IsDisabled).GetAttributeValue<bool>(Schema.IsDisabled), role + " approver is disabled.");
    }
    internal static void Check(bool ok, string message)
    {
            if (!ok)
            {
                throw new InvalidPluginExecutionException(message);
            }
    }
    internal static int Status(IOrganizationService svc, Guid requestId)
    {
        var status = Get(svc, Schema.Request, requestId, Schema.Status).GetAttributeValue<OptionSetValue>(Schema.Status);
        Check(status != null, "Request status is missing.");
        return status.Value;
    }

    internal static void Draft(IOrganizationService svc, Guid requestId)
            => Check(Status(svc, requestId) == Schema.Draft, "Only Draft requests can be modified.");
    internal static void RequireIdr(IOrganizationService svc, Entity row)
    {
        var currency = row.GetAttributeValue<EntityReference>(Schema.TransactionCurrencyId);
        Check(currency != null, "Currency is required (IDR).");
        var c = Get(svc, Schema.TransactionCurrency, currency.Id, Schema.IsoCurrencyCode);
        Check(string.Equals(c.GetAttributeValue<string>(Schema.IsoCurrencyCode), "IDR", StringComparison.OrdinalIgnoreCase), "Only IDR is supported by this MVP.");
    }
    internal static decimal Total(IOrganizationService svc, Guid requestId, out int count)
    {
        var q = new QueryExpression(Schema.Item) { ColumnSet = new ColumnSet(PurchaseItemSchema.LineTotal, Schema.TransactionCurrencyId), PageInfo = new PagingInfo { Count = 5000, PageNumber = 1 } };
        q.Criteria.AddCondition(Schema.Parent, ConditionOperator.Equal, requestId);
        decimal sum = 0; count = 0;
        while (true)
        {
            var page = svc.RetrieveMultiple(q);
            foreach (var row in page.Entities)
            {
                RequireIdr(svc, row);
                var money = row.GetAttributeValue<Money>(PurchaseItemSchema.LineTotal);
                Check(money != null && money.Value > 0, $"Purchase Item {row.Id} has invalid line total: {(money == null ? "<null>" : money.Value.ToString())}.");
                checked { sum += money.Value; }
                count++;
            }
            if (!page.MoreRecords) break;
            q.PageInfo.PageNumber++;
            q.PageInfo.PagingCookie = page.PagingCookie;
        }
        return sum;
    }
    internal static void SetStatus(IOrganizationService svc, IPluginExecutionContext ctx, Guid requestId, int status)
    {
        ctx.SharedVariables[Schema.InternalStatusMarker] = requestId;
        var e = new Entity(Schema.Request, requestId);
        e[Schema.Status] = new OptionSetValue(status);
        svc.Update(e);
    }
    internal static void CreateApproval(IOrganizationService svc, Guid requestId, int level, EntityReference approver)
    {
        Check(approver != null, "Approver is not configured.");
        var a = new Entity(Schema.Approval);
        a[PurchaseApprovalSchema.Name] = level == Schema.Manager ? "Manager Approval" : "Finance Approval";
        a[Schema.Parent] = new EntityReference(Schema.Request, requestId);
        a[PurchaseApprovalSchema.Level] = new OptionSetValue(level);
        a[PurchaseApprovalSchema.Decision] = new OptionSetValue(Schema.DecisionPending);
        a[PurchaseApprovalSchema.Approver] = approver;
        svc.Create(a);
    }
    internal static void Audit(IOrganizationService svc, IPluginExecutionContext ctx, Guid requestId, string action, string details)
    {
        var a = new Entity(Schema.Audit);
        a[PurchaseAuditSchema.Name] = action;
        a[Schema.Parent] = new EntityReference(Schema.Request, requestId);
        a[PurchaseAuditSchema.Action] = action;
        a[PurchaseAuditSchema.Details] = details;
        a[PurchaseAuditSchema.PerformedBy] = new EntityReference(Schema.SystemUser, ctx.InitiatingUserId);
        svc.Create(a);
    }
}

