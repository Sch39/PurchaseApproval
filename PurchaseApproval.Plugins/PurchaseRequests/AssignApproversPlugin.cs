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
        if (target.Contains(Schema.TransactionCurrencyId)) Data.RequireIdr(service, target);

        target[PurchaseRequestSchema.Requester] = new EntityReference(Schema.SystemUser, context.InitiatingUserId);
        target[PurchaseRequestSchema.ManagerApprover] = Data.Manager(service, context.InitiatingUserId);
        target[PurchaseRequestSchema.FinanceApprover] = policy.FinanceApprover;
        target[PurchaseRequestSchema.Status] = new OptionSetValue(Schema.Draft);
        target[PurchaseRequestSchema.TotalAmount] = new Money(0);
        target[PurchaseRequestSchema.SubmittedOn] = null;
        target[PurchaseRequestSchema.RequiresFinanceApproval] = false;
    }
}