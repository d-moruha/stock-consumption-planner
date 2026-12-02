namespace StockConsumptionPlanner.App.Features.WbsHierarchy.Shared;

public sealed record WbsNodeDto(
    int Id,
    int? ParentId,
    string Name,
    int Level,
    int SortOrder,
    int Version,
    int MappedCount,
    int RuleCount,
    int ChildCount,
    IReadOnlyList<string> Path);

public sealed record WbsHierarchyDto(int Revision, IReadOnlyList<WbsNodeDto> Nodes);

public sealed record WbsElementDto(
    string WbsElement,
    bool InTemplate,
    string? TypeCode,
    string? Factory,
    string? Year,
    bool IsNoYear,
    string? WorkObject,
    string? Clarification,
    string? SubClarification,
    string? Detail,
    int? NodeId,
    IReadOnlyList<string> Path,
    WbsResolutionSource ResolvedBy,
    int? RuleId,
    int ActiveRowCount,
    decimal TotalStockValue,
    bool InCurrentStock);

public sealed record WbsPathDto(
    string WbsElement,
    string TypeCode,
    string Factory,
    string Year,
    string WorkObject,
    string Clarification,
    string? SubClarification,
    string Detail,
    WbsResolutionSource ResolvedBy,
    int NodeId,
    string? Level1,
    string? Level2,
    string? Level3,
    string? Level4,
    string? Level5);

public sealed record WbsRuleDto(
    int Id,
    int NodeId,
    IReadOnlyList<string> NodePath,
    int Position,
    string? TypeCode,
    string? Factory,
    string? Year,
    string? WorkObject,
    string? Clarification,
    string? SubClarification,
    string Pattern,
    int Specificity,
    int MatchCount);

public sealed record WbsRulesDto(int Revision, IReadOnlyList<WbsRuleDto> Rules);

public sealed record WbsRulePreviewDto(
    string Pattern,
    int MatchCount,
    int ResolvedElsewhereCount,
    IReadOnlyList<string> Sample);

public sealed record WbsStockSummary(
    string WbsElement,
    int ActiveRowCount,
    decimal TotalStockValue);
