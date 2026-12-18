using Microsoft.Xrm.Sdk;
using System;
using System.Globalization;
using System.Text;
namespace PurchaseApproval.Plugins.Common;

public abstract class PluginBase : IPlugin
{
    private const int MaxDiagnosticLength = 6000;

    public void Execute(IServiceProvider serviceProvider)
    {
        var ctx = (IPluginExecutionContext)serviceProvider.GetService(typeof(IPluginExecutionContext));
        var factory = (IOrganizationServiceFactory)serviceProvider.GetService(typeof(IOrganizationServiceFactory));
        var trace = (ITracingService)serviceProvider.GetService(typeof(ITracingService));

        if (ctx == null || factory == null || trace == null)
         {
              throw new InvalidPluginExecutionException("Failed to retrieve plugin execution context, service factory, or tracing service.");
        }

        var service = factory.CreateOrganizationService(ctx.UserId);
        var step = $"{GetType().Name} | {ctx.MessageName} | {ctx.PrimaryEntityName} | depth={ctx.Depth}";
        trace.Trace("ENTER {0}", step);
        var watch = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            Run(ctx, service, trace);
            trace.Trace("EXIT OK {0} ({1} ms)", step, watch.ElapsedMilliseconds);
        }
        catch (InvalidPluginExecutionException ex)
        {
            trace.Trace("FAIL (business rule) {0} after {1} ms: {2}", step, watch.ElapsedMilliseconds, ex.Message);
            throw;
        }
        catch (Exception ex)
        {
            trace.Trace("FAIL (unexpected) {0} after {1} ms:\n{2}\n{3}", step, watch.ElapsedMilliseconds, ex, DiagnosticDump(ctx));
            throw new InvalidPluginExecutionException("An unexpected error occurred while executing the plugin.", ex);
        }
    }

    private static string DiagnosticDump(IPluginExecutionContext ctx)
    {
        var sb = new StringBuilder();
        sb.AppendLine("--- context ---");
        sb.AppendLine($"Message={ctx.MessageName} Entity={ctx.PrimaryEntityName} Id={ctx.PrimaryEntityId} Depth={ctx.Depth} Stage={ctx.Stage} Mode={ctx.Mode}");
        sb.AppendLine($"UserId={ctx.UserId} InitiatingUserId={ctx.InitiatingUserId} CorrelationId={ctx.CorrelationId} OperationId={ctx.OperationId} Org={ctx.OrganizationName}");

        sb.AppendLine("--- InputParameters ---");
        foreach (var kv in ctx.InputParameters)
        {
            if (kv.Value is Entity entity)
                AppendEntity(sb, kv.Key, entity);
            else
                sb.AppendLine($"{kv.Key}={FormatValue(kv.Value)}");
        }

        AppendImages(sb, "PreEntityImages", ctx.PreEntityImages);
        AppendImages(sb, "PostEntityImages", ctx.PostEntityImages);

        sb.AppendLine($"SharedVariables=[{string.Join(", ", ctx.SharedVariables.Keys)}]");

        if (sb.Length > MaxDiagnosticLength)
            return sb.ToString(0, MaxDiagnosticLength) + "\n...(truncated)";
        return sb.ToString();
    }

    private static void AppendImages(StringBuilder sb, string label, EntityImageCollection images)
    {
        sb.AppendLine($"--- {label} ---");
        foreach (var kv in images)
            AppendEntity(sb, kv.Key, kv.Value);
    }

    private static void AppendEntity(StringBuilder sb, string label, Entity e)
    {
        sb.AppendLine($"{label} ({e.LogicalName}:{e.Id}) attributes={e.Attributes.Count}");
        foreach (var kv in e.Attributes)
            sb.AppendLine($"  {kv.Key}={FormatValue(kv.Value)} ({kv.Value?.GetType().Name ?? "null"})");
    }

    private static string FormatValue(object value) => value switch
    {
        null => "<null>",
        EntityReference er => $"{er.LogicalName}:{er.Id}",
        OptionSetValue os => os.Value.ToString(CultureInfo.InvariantCulture),
        Money m => m.Value.ToString(CultureInfo.InvariantCulture),
        Entity e => $"<Entity {e.LogicalName}:{e.Id}>",
        EntityCollection ec => $"<EntityCollection count={ec.Entities.Count}>",
        string s => s.Length > 200 ? s.Substring(0, 200) + "..." : s,
        _ => value.ToString()
    };

    protected abstract void Run(IPluginExecutionContext context, IOrganizationService service, ITracingService trace);
    protected static Entity Target(IPluginExecutionContext context)=> context.InputParameters.Contains("Target") ? context.InputParameters["Target"] as Entity : null;
    protected static Entity Image(IPluginExecutionContext context, bool preImage = true)
    {
        var images = preImage ? context.PreEntityImages : context.PostEntityImages;
        var imageName = preImage ? Schema.PreImage : Schema.PostImage;
        return images.Contains(imageName) ? images[imageName] : null;
    }
    protected static void Require(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidPluginExecutionException(message);
        }
    }

    protected static int? Choice(Entity e, string name)
    {
        var optionSetValue = e?.GetAttributeValue<OptionSetValue>(name);
        if (optionSetValue == null)
        {
            throw new InvalidPluginExecutionException($"Missing required choice field '{name}' on entity '{e?.LogicalName}' with ID '{e?.Id}'.");
        }

        return optionSetValue.Value;
    }
}