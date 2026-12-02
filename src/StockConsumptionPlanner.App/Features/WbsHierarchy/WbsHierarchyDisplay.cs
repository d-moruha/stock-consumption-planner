using System.Globalization;
using Microsoft.Extensions.Localization;
using StockConsumptionPlanner.App.Features.WbsHierarchy.Shared;

namespace StockConsumptionPlanner.App.Features.WbsHierarchy;

public sealed record WbsStatus(string Message, bool IsError);

public static class WbsHierarchyDisplay
{
    public const string PathSeparator = " › ";

    public static string FormatPath(IReadOnlyList<string> path) => string.Join(PathSeparator, path);

    public static string FormatValue(decimal value) =>
        value.ToString("N2", CultureInfo.CurrentCulture);

    public static string LocalizeError(IStringLocalizer localizer, WbsHierarchyError error)
    {
        ArgumentNullException.ThrowIfNull(localizer);
        ArgumentNullException.ThrowIfNull(error);

        return localizer[$"Error_{error.Code}"];
    }

    public static string LocalizeRuleProblem(IStringLocalizer localizer, WbsRuleProblem problem)
    {
        ArgumentNullException.ThrowIfNull(localizer);
        return localizer[$"RuleProblem_{problem}"];
    }

    public static string FormatSource(IStringLocalizer localizer, WbsElementDto element)
    {
        ArgumentNullException.ThrowIfNull(localizer);
        ArgumentNullException.ThrowIfNull(element);

        return element.ResolvedBy switch
        {
            WbsResolutionSource.Exact => localizer["SourceExact"],
            WbsResolutionSource.Rule => localizer["SourceRule", element.RuleId ?? 0],
            _ => localizer["SourceNone"]
        };
    }

    public static WbsTree ToTree(WbsHierarchyDto hierarchy)
    {
        ArgumentNullException.ThrowIfNull(hierarchy);
        return new WbsTree(hierarchy.Nodes.Select(node =>
            new WbsNodeSnapshot(node.Id, node.ParentId, node.Name, node.SortOrder)));
    }
}
