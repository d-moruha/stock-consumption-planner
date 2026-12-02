namespace StockConsumptionPlanner.App.Features.WbsHierarchy.Shared;

public enum WbsHierarchyErrorCode
{
    Validation,
    NotFound,
    DuplicateName,
    DuplicateRule,
    StaleVersion,
    MaxDepthExceeded,
    MoveIntoOwnSubtree,
    NodeNotEmpty,
    OverridesInheritedRule,
    RuleNotExtended,
    AmbiguousInheritedRule
}

public sealed record WbsHierarchyError(WbsHierarchyErrorCode Code, string Message)
{
    public int StatusCode => Code switch
    {
        WbsHierarchyErrorCode.Validation => StatusCodes.Status400BadRequest,
        WbsHierarchyErrorCode.NotFound => StatusCodes.Status404NotFound,
        WbsHierarchyErrorCode.DuplicateName
            or WbsHierarchyErrorCode.DuplicateRule
            or WbsHierarchyErrorCode.StaleVersion => StatusCodes.Status409Conflict,
        _ => StatusCodes.Status422UnprocessableEntity
    };

    public IResult ToHttpResult()
    {
        return Results.Problem(
            detail: Message,
            statusCode: StatusCode,
            title: Code.ToString(),
            extensions: new Dictionary<string, object?> { ["code"] = Code.ToString() });
    }

    public static WbsHierarchyError Validation(string message) =>
        new(WbsHierarchyErrorCode.Validation, message);

    public static WbsHierarchyError NodeNotFound(int id) =>
        new(WbsHierarchyErrorCode.NotFound, $"WBS hierarchy node {id} was not found.");

    public static WbsHierarchyError RuleNotFound(int id) =>
        new(WbsHierarchyErrorCode.NotFound, $"WBS mapping rule {id} was not found.");

    public static WbsHierarchyError StaleVersion() =>
        new(
            WbsHierarchyErrorCode.StaleVersion,
            "The hierarchy was changed by someone else. Reload it and try again.");

    public static WbsHierarchyError DuplicateName(string name) =>
        new(
            WbsHierarchyErrorCode.DuplicateName,
            $"A node named '{name}' already exists at this place in the hierarchy.");

    public static WbsHierarchyError DuplicateRule(WbsRulePattern pattern) =>
        new(WbsHierarchyErrorCode.DuplicateRule, $"A rule for {pattern} already exists.");

    public static WbsHierarchyError MaxDepthExceeded() =>
        new(
            WbsHierarchyErrorCode.MaxDepthExceeded,
            $"The hierarchy can have at most {WbsHierarchyRules.MaxDepth} levels.");

    public static WbsHierarchyError MoveIntoOwnSubtree() =>
        new(
            WbsHierarchyErrorCode.MoveIntoOwnSubtree,
            "A node cannot be moved under itself or one of its descendants.");

    public static WbsHierarchyError OverridesInheritedRule() =>
        new(
            WbsHierarchyErrorCode.OverridesInheritedRule,
            "A child rule cannot change a segment the parent rule already sets.");

    public static WbsHierarchyError RuleNotExtended() =>
        new(
            WbsHierarchyErrorCode.RuleNotExtended,
            "Add a segment the parent rule left empty.");

    public static WbsHierarchyError AmbiguousInheritedRule() =>
        new(
            WbsHierarchyErrorCode.AmbiguousInheritedRule,
            "The parent node has more than one rule. "
            + "Set a segment that chooses which one to extend.");

    public static WbsHierarchyError NodeNotEmpty() =>
        new(
            WbsHierarchyErrorCode.NodeNotEmpty,
            "Only a node without child nodes, WBS mappings, and rules can be deleted.");
}

public sealed record WbsHierarchyResult<T>(T? Value, WbsHierarchyError? Error)
{
    public bool IsSuccess => Error is null;

    public static WbsHierarchyResult<T> Success(T value) => new(value, null);

    public static WbsHierarchyResult<T> Failure(WbsHierarchyError error) => new(default, error);

    public static implicit operator WbsHierarchyResult<T>(WbsHierarchyError error) =>
        Failure(error);
}
