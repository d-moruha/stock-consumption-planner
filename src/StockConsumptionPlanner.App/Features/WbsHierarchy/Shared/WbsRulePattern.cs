namespace StockConsumptionPlanner.App.Features.WbsHierarchy.Shared;

public enum WbsRuleProblem
{
    NoSegment,
    TypeCode,
    Factory,
    Year,
    WorkObject,
    Clarification,
    SubClarification
}

/// <summary>Template segments a rule must equal; <c>null</c> means any value.</summary>
public sealed record WbsRulePattern(
    string? TypeCode = null,
    string? Factory = null,
    string? Year = null,
    string? WorkObject = null,
    string? Clarification = null,
    string? SubClarification = null)
{
    public const string AnySegment = "*";

    public int Specificity =>
        new[] { TypeCode, Factory, Year, WorkObject, Clarification, SubClarification }
            .Count(segment => segment is not null);

    public bool Matches(WbsElementCode code)
    {
        ArgumentNullException.ThrowIfNull(code);

        return SegmentMatches(TypeCode, code.TypeCode)
            && SegmentMatches(Factory, code.Factory)
            && SegmentMatches(Year, code.Year)
            && SegmentMatches(WorkObject, code.WorkObject)
            && SegmentMatches(Clarification, code.Clarification)
            && (SubClarification is null
                || string.Equals(
                    SubClarification,
                    code.SubClarification,
                    StringComparison.Ordinal));
    }

    public bool ConflictsWith(WbsRulePattern other)
    {
        ArgumentNullException.ThrowIfNull(other);

        return Differs(TypeCode, other.TypeCode)
            || Differs(Factory, other.Factory)
            || Differs(Year, other.Year)
            || Differs(WorkObject, other.WorkObject)
            || Differs(Clarification, other.Clarification)
            || Differs(SubClarification, other.SubClarification);
    }

    public bool Refines(WbsRulePattern ancestor)
    {
        ArgumentNullException.ThrowIfNull(ancestor);

        return !ConflictsWith(ancestor)
            && Covers(TypeCode, ancestor.TypeCode)
            && Covers(Factory, ancestor.Factory)
            && Covers(Year, ancestor.Year)
            && Covers(WorkObject, ancestor.WorkObject)
            && Covers(Clarification, ancestor.Clarification)
            && Covers(SubClarification, ancestor.SubClarification);
    }

    public WbsRulePattern MergeUnder(WbsRulePattern ancestor)
    {
        ArgumentNullException.ThrowIfNull(ancestor);

        return new WbsRulePattern(
            ancestor.TypeCode ?? TypeCode,
            ancestor.Factory ?? Factory,
            ancestor.Year ?? Year,
            ancestor.WorkObject ?? WorkObject,
            ancestor.Clarification ?? Clarification,
            ancestor.SubClarification ?? SubClarification);
    }

    public WbsRulePattern Without(WbsRulePattern inherited)
    {
        ArgumentNullException.ThrowIfNull(inherited);

        return new WbsRulePattern(
            inherited.TypeCode is null ? TypeCode : null,
            inherited.Factory is null ? Factory : null,
            inherited.Year is null ? Year : null,
            inherited.WorkObject is null ? WorkObject : null,
            inherited.Clarification is null ? Clarification : null,
            inherited.SubClarification is null ? SubClarification : null);
    }

    public WbsRulePattern Normalize()
    {
        return new WbsRulePattern(
            Clean(TypeCode),
            Clean(Factory),
            Clean(Year),
            Clean(WorkObject),
            Clean(Clarification),
            Clean(SubClarification));
    }

    public WbsRuleProblem? FindProblem()
    {
        if (Specificity == 0)
        {
            return WbsRuleProblem.NoSegment;
        }

        if (!IsSegment(TypeCode, 3, IsLetter))
        {
            return WbsRuleProblem.TypeCode;
        }

        if (!IsSegment(Factory, 4, IsLetterOrDigit))
        {
            return WbsRuleProblem.Factory;
        }

        if (!IsSegment(Year, 2, IsDigit))
        {
            return WbsRuleProblem.Year;
        }

        if (!IsSegment(WorkObject, 5, IsLetterOrDigit))
        {
            return WbsRuleProblem.WorkObject;
        }

        if (!IsSegment(Clarification, 2, IsDigit))
        {
            return WbsRuleProblem.Clarification;
        }

        return IsSegment(SubClarification, 2, IsDigit) ? null : WbsRuleProblem.SubClarification;
    }

    /// <summary>Returns a validation message, or <c>null</c> when the pattern is valid.</summary>
    public string? Validate()
    {
        return FindProblem() switch
        {
            null => null,
            WbsRuleProblem.NoSegment => "A rule needs at least one segment.",
            WbsRuleProblem.TypeCode => "Type must be 3 letters A–Z.",
            WbsRuleProblem.Factory => "Factory must be 4 letters A–Z or digits.",
            WbsRuleProblem.Year => "Year must be 2 digits.",
            WbsRuleProblem.WorkObject => "Work object must be 5 letters A–Z or digits.",
            WbsRuleProblem.Clarification => "Clarification must be 2 digits.",
            _ => "Sub-clarification must be 2 digits."
        };
    }

    public override string ToString()
    {
        string text = string.Join(
            '-',
            Show(TypeCode),
            Show(Factory),
            Show(Year),
            Show(WorkObject)) + "." + Show(Clarification);
        return SubClarification is null ? text : text + "." + SubClarification;
    }

    private static bool Differs(string? left, string? right)
    {
        return left is not null
            && right is not null
            && !string.Equals(left, right, StringComparison.Ordinal);
    }

    private static bool Covers(string? value, string? ancestor)
    {
        return ancestor is null || value is not null;
    }

    private static bool SegmentMatches(string? pattern, string value)
    {
        return pattern is null || string.Equals(pattern, value, StringComparison.Ordinal);
    }

    private static string? Clean(string? segment)
    {
        return string.IsNullOrWhiteSpace(segment) ? null : segment.Trim().ToUpperInvariant();
    }

    private static string Show(string? segment) => segment ?? AnySegment;

    private static bool IsSegment(string? segment, int length, Func<char, bool> isAllowed)
    {
        return segment is null || (segment.Length == length && segment.All(isAllowed));
    }

    private static bool IsLetter(char value) => value is >= 'A' and <= 'Z';

    private static bool IsDigit(char value) => value is >= '0' and <= '9';

    private static bool IsLetterOrDigit(char value) => IsLetter(value) || IsDigit(value);
}
