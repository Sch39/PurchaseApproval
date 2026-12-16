namespace PurchaseApproval.Plugins.PurchaseItems;

using Microsoft.Xrm.Sdk;

public class CalculateLineTotalPlugin : IPlugin
{
    public void Execute(IServiceProvider serviceProvider)
    {
        var context = (IPluginExecutionContext) serviceProvider.GetService(typeof(IPluginExecutionContext));

        if (!context.InputParameters.Contains("Target") ||
                !(context.InputParameters["Target"] is Entity target))
            return;

        if (target.LogicalName != "pas_purchaseitem")
            return;

        Entity previous = null;

        if (context.MessageName == "Update")
        {
            if (!context.PreEntityImages.Contains("PreImage"))
                throw new InvalidPluginExecutionException(
                    "Purchase Item PreImage is required.");

            previous = context.PreEntityImages["PreImage"];
        }

        int quantity = target.Contains("sch39_quantity")
                ? target.GetAttributeValue<int>("sch39_quantity")
                : previous != null
                    ? previous.GetAttributeValue<int>("sch39_quantity")
                    : 0;

        Money unitPrice = target.Contains("sch39_unitprice")
                ? target.GetAttributeValue<Money>("sch39_unitprice")
                : previous != null
                    ? previous.GetAttributeValue<Money>("sch39_unitprice")
                    : null;

        if (quantity <= 0)
            throw new InvalidPluginExecutionException(
                "Quantity must be greater than zero.");

        if (unitPrice == null || unitPrice.Value <= 0)
            throw new InvalidPluginExecutionException(
                "Unit Price must be greater than zero.");

        decimal total = quantity * unitPrice.Value;

        target["sch39_linetotal"] = new Money(total);
    }
}