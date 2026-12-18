using Microsoft.Xrm.Sdk;
using PurchaseApproval.Plugins.Common;

namespace PurchaseApproval.Plugins.PurchaseRequests;

public class AssignApproversPlugin : PluginBase
{
    protected override void Run(IPluginExecutionContext context, IOrganizationService service, ITracingService trace)
    {
        var target = Target(context);
        Require(target != null, "Target is required");

        var policy = Data.LoadPolicy(service);
        if (target.Contains("transactioncurrencyid")) Data.RequireIdr(service, target);

        target["sch39_requester"] = new EntityReference("systemuser", context.InitiatingUserId);
        target["sch39_managerapprover"] = Data.Manager(service, context.InitiatingUserId);
        target["sch39_financeapprover"] = policy.FinanceApprover;
        target[Schema.Status] = new OptionSetValue(Schema.Draft);
        target["sch39_totalamount"] = new Money(0);
        target["sch39_submittedon"] = null;
        target["sch39_requiresfinanceapproval"] = false;
    }
}