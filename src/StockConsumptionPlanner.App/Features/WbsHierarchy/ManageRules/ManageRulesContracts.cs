using StockConsumptionPlanner.App.Features.WbsHierarchy.Shared;

namespace StockConsumptionPlanner.App.Features.WbsHierarchy.ManageRules;

public sealed record WbsRuleRequest(
    int NodeId,
    string? TypeCode,
    string? Factory,
    string? Year,
    string? WorkObject,
    string? Clarification,
    string? SubClarification,
    int Revision,
    string? FurtherDetails = null)
{
    public WbsRulePattern ToPattern()
    {
        return new WbsRulePattern(
                TypeCode,
                Factory,
                Year,
                WorkObject,
                Clarification,
                SubClarification,
                FurtherDetails)
            .Normalize();
    }
}

public sealed record ReorderWbsRulesRequest(IReadOnlyList<int>? RuleIds, int Revision);
