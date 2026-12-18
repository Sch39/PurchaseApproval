
namespace PurchaseApproval.Plugins.PurchaseItems;

using System;
using System.Diagnostics;
using Microsoft.Xrm.Sdk;
using PurchaseApproval.Plugins.Common;

public class CalculateLineTotalPlugin : PluginBase
{
    protected override void Run(IPluginExecutionContext context, IOrganizationService service, ITracingService trace)
    {
        var target = Target(context);
        if (target == null) return;
        var oldData = Image(context, true);
        int? qty = target.Contains(PurchaseItemSchema.Qty) ? target.GetAttributeValue<int>(PurchaseItemSchema.Qty) : oldData?.GetAttributeValue<int>(PurchaseItemSchema.Qty);
        var price = target.Contains(PurchaseItemSchema.UnitPrice) ? target.GetAttributeValue<Money>(PurchaseItemSchema.UnitPrice)?.Value : oldData?.GetAttributeValue<Money>(PurchaseItemSchema.UnitPrice)?.Value;
        Require(qty != null && qty.Value > 0 && price != null && price.Value > 0, "Quantity and Unit Price are required and must be positive.");
        target[PurchaseItemSchema.LineTotal] = new Money(qty.Value * price.Value);
    }
}
