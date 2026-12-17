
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
        int? qty = target.Contains("sch39_quantity") ? target.GetAttributeValue<int>("sch39_quantity") : oldData?.GetAttributeValue<int>("sch39_quantity");
        var price = target.Contains("sch39_unitprice") ? target.GetAttributeValue<Money>("sch39_unitprice")?.Value : oldData?.GetAttributeValue<Money>("sch39_unitprice")?.Value;
        Require(qty != null && qty.Value > 0 && price != null && price.Value > 0, "Quantity and Unit Price are required and must be positive.");
        target["sch39_linetotal"] = new Money(qty.Value * price.Value);
    }
}
