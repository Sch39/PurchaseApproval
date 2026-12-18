using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;
using PurchaseApproval.Plugins.Common;
using System;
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
            ColumnSet = new ColumnSet("sch39_manager_threshold", "sch39_finance_threshold", "sch39_finance_approver"),
            TopCount = 1
        };
        q.Criteria.AddCondition("sch39_key", ConditionOperator.Equal, "DEFAULT");
        
        var rows = svc.RetrieveMultiple(q).Entities;
        Check(rows.Count == 1, "Policy configuration not found or multiple configurations exist.");
        var e = rows[0];
        Check(e.Contains("sch39_manager_threshold") && e.Contains("sch39_finance_threshold") && e.Contains("sch39_finance_approver"), "Policy threshold values are missing.");
        var p = new Policy
        {
            ManagerThreshold = e.GetAttributeValue<decimal>("sch39_manager_threshold"),
            FinanceThreshold = e.GetAttributeValue<decimal>("sch39_finance_threshold"),
            FinanceApprover = e.GetAttributeValue<EntityReference>("sch39_finance_approver")
        };
        Check(p.ManagerThreshold > 0 && p.FinanceThreshold > p.ManagerThreshold, "Invalid policy thresholdSchema.");
        return p;
    }

    internal static EntityReference Manager(IOrganizationService svc, Guid userId)=> Get(svc, "systemuser", userId, "parentsystemuserid").GetAttributeValue<EntityReference>("parentsystemuserid");
    internal static void ValidApprover(IOrganizationService svc, EntityReference user, Guid requester, string role)
    {
        Check(user != null && user.LogicalName  == "systemuser" && user.Id != requester, role + " approver missing or self-approval attempted.");
        Check(!Get(svc, "systemuser", user.Id, "isdisabled").GetAttributeValue<bool>("isdisabled"), role + " approver is disabled.");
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
        var currency = row.GetAttributeValue<EntityReference>("transactioncurrencyid");
        Check(currency != null, "Currency is required (IDR).");
        var c = Get(svc, "transactioncurrency", currency.Id, "isocurrencycode");
        Check(string.Equals(c.GetAttributeValue<string>("isocurrencycode"), "IDR", StringComparison.OrdinalIgnoreCase), "Only IDR is supported by this MVP.");
    }
    internal static decimal Total(IOrganizationService svc, Guid requestId, out int count)
    {
        var q = new QueryExpression(Schema.Item) { ColumnSet = new ColumnSet("sch39_linetotal", "transactioncurrencyid"), PageInfo = new PagingInfo { Count = 5000, PageNumber = 1 } };
        q.Criteria.AddCondition(Schema.Parent, ConditionOperator.Equal, requestId);
        decimal sum = 0; count = 0;
        while (true)
        {
            var page = svc.RetrieveMultiple(q);
            foreach (var row in page.Entities)
            {
                RequireIdr(svc, row);
                var money = row.GetAttributeValue<Money>("sch39_linetotal");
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
        a["sch39_approvalname"] = level == Schema.Manager ? "Manager Approval" : "Finance Approval";
        a[Schema.Parent] = new EntityReference(Schema.Request, requestId);
        a["sch39_approvallevel"] = new OptionSetValue(level);
        a[Schema.Decision] = new OptionSetValue(Schema.DecisionPending);
        a["sch39_approver"] = approver;
        svc.Create(a);
    }
    internal static void Audit(IOrganizationService svc, IPluginExecutionContext ctx, Guid requestId, string action, string details)
    {
        var a = new Entity(Schema.Audit);
        a["sch39_eventname"] = action;
        a[Schema.Parent] = new EntityReference(Schema.Request, requestId);
        a["sch39_action"] = action;
        a["sch39_details"] = details;
        a["sch39_performedby"] = new EntityReference("systemuser", ctx.InitiatingUserId);
        svc.Create(a);
    }
}

