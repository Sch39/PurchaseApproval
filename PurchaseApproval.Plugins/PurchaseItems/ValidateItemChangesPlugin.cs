using Microsoft.Xrm.Sdk;
using PurchaseApproval.Plugins.Common;
using System;
namespace PurchaseApproval.Plugins.PurchaseItems;

public class ValidateItemChangesPlugin : PluginBase
{
    protected override void Run(IPluginExecutionContext context, IOrganizationService service, ITracingService trace)
    {
        var target = Target(context);
        var oldData = Image(context, true);
        if (context.MessageName is MessageNames.Update or MessageNames.Delete && oldData == null)
            throw new InvalidPluginExecutionException($"Purchase Item PreImage is required for {context.MessageName}.");
        var oldParent = oldData?.GetAttributeValue<EntityReference>(Schema.Parent);
        if (context.MessageName is MessageNames.Update or MessageNames.Delete && oldParent == null)
            throw new InvalidPluginExecutionException($"Purchase Item PreImage must include '{Schema.Parent}'.");
        var newParent = target != null && target.Contains(Schema.Parent) ? target.GetAttributeValue<EntityReference>(Schema.Parent) : oldParent;

        if (context.MessageName == MessageNames.Create)
        {
                    newParent = target.GetAttributeValue<EntityReference>(Schema.Parent);
        }
        Require(context.MessageName == MessageNames.Delete ? oldParent != null : newParent != null, "Purchase Request lookup is required.");

        if (oldParent != null) Data.Draft(service, oldParent.Id);
        if (newParent != null && (oldParent==null || newParent.Id != oldParent.Id))
        {
            Data.Draft(service, newParent.Id);
        }

        if (context.MessageName == MessageNames.Update && target != null && target.Contains(PurchaseItemSchema.LineTotal))
            Require(false, "Line Total is system managed.");
        if (target != null && target.Contains(Schema.TransactionCurrencyId)) Data.RequireIdr(service, target);
        if (context.MessageName == MessageNames.Create && target != null) target.Attributes.Remove(PurchaseItemSchema.LineTotal);
    }
}