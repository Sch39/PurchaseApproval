using Microsoft.Xrm.Sdk;
using PurchaseApproval.Plugins.Common;
using System;

namespace PurchaseApproval.Plugins.PurchaseItems;

public class RecalculateRequestTotalPlugin : PluginBase
{
    protected override void Run(IPluginExecutionContext context, IOrganizationService service, ITracingService trace)
    {
        var ids = new HashSet<Guid>();
        var preImage = Image(context)?.GetAttributeValue<EntityReference>(Schema.Parent);
        var postImage = Image(context, false)?.GetAttributeValue<EntityReference>(Schema.Parent);

        if (preImage != null) ids.Add(preImage.Id);
        if (postImage != null) ids.Add(postImage.Id);

        Require(ids.Count > 0, "No parent request found in pre/post images.");

        foreach (var id in ids)
        {
            Data.Draft(service, id);
            int count;
            var total = Data.Total(service, id, out count);
            var request = new Entity(Schema.Request, id);
            request[PurchaseRequestSchema.TotalAmount] = new Money(total);
            service.Update(request);
        }
    }
}