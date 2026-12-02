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

    public const int TypeCodeLength = 3;

    public const int FactoryLength = 4;

    public const int YearLength = 2;

    public const int WorkObjectLength = 5;

    public const int DetailLength = 2;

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
                || GlobMatches(SubClarification, code.SubClarification ?? string.Empty));
    }

    public bool IsStricterThan(WbsRulePattern other)
    {
        ArgumentNullException.ThrowIfNull(other);

        return Refines(other) && !other.Refines(this);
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
            Narrower(TypeCode, ancestor.TypeCode),
            Narrower(Factory, ancestor.Factory),
            Narrower(Year, ancestor.Year),
            Narrower(WorkObject, ancestor.WorkObject),
            Narrower(Clarification, ancestor.Clarification),
            Narrower(SubClarification, ancestor.SubClarification));
    }

    public WbsRulePattern Without(WbsRulePattern inherited)
    {
        ArgumentNullException.ThrowIfNull(inherited);

        return new WbsRulePattern(
            Own(TypeCode, inherited.TypeCode),
            Own(Factory, inherited.Factory),
            Own(Year, inherited.Year),
            Own(WorkObject, inherited.WorkObject),
            Own(Clarification, inherited.Clarification),
            Own(SubClarification, inherited.SubClarification));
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

        IReadOnlyList<WbsRuleProblem> problems = SegmentProblems();
        return problems.Count == 0 ? null : problems[0];
    }

    /// <summary>Every segment that cannot match a value of the template's width.</summary>
    public IReadOnlyList<WbsRuleProblem> SegmentProblems()
    {
        List<WbsRuleProblem> problems = [];
        AddIfInvalid(problems, TypeCode, TypeCodeLength, IsLetter, WbsRuleProblem.TypeCode);
        AddIfInvalid(
            problems,
            Factory,
            FactoryLength,
            IsLetterOrDigit,
            WbsRuleProblem.Factory);
        AddIfInvalid(problems, Year, YearLength, IsDigit, WbsRuleProblem.Year);
        AddIfInvalid(
            problems,
            WorkObject,
            WorkObjectLength,
            IsLetterOrDigit,
            WbsRuleProblem.WorkObject);
        AddIfInvalid(
            problems,
            Clarification,
            DetailLength,
            IsDigit,
            WbsRuleProblem.Clarification);
        AddIfInvalid(
            problems,
            SubClarification,
            DetailLength,
            IsDigit,
            WbsRuleProblem.SubClarification);
        return problems;
    }

    /// <summary>Returns a validation message, or <c>null</c> when the pattern is valid.</summary>
    public string? Validate()
    {
        return FindProblem() switch
        {
            null => null,
            WbsRuleProblem.NoSegment => "A rule needs at least one segment.",
            WbsRuleProblem.TypeCode => "Type is 3 characters: letters A–Z, ? or *.",
            WbsRuleProblem.Factory => "Factory is 4 characters: letters A–Z, digits, ? or *.",
            WbsRuleProblem.Year => "Year is 2 characters: digits, ? or *.",
            WbsRuleProblem.WorkObject =>
                "Work object is 5 characters: letters A–Z, digits, ? or *.",
            WbsRuleProblem.Clarification => "Detail is 2 characters: digits, ? or *.",
            _ => "Sub-detail is 2 characters: digits, ? or *."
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

    private static bool Differs(string? child, string? parent)
    {
        return child is not null && parent is not null && !IsSubset(child, parent);
    }

    private static bool Covers(string? value, string? ancestor)
    {
        return ancestor is null || value is not null;
    }

    private static bool SegmentMatches(string? pattern, string value)
    {
        return pattern is null || GlobMatches(pattern, value);
    }

    private static string? Narrower(string? child, string? parent)
    {
        if (child is null)
        {
            return parent;
        }

        if (parent is null || IsSubset(child, parent))
        {
            return child;
        }

        return parent;
    }

    private static string? Own(string? child, string? parent)
    {
        if (parent is null)
        {
            return child;
        }

        if (child is null || (IsSubset(child, parent) && IsSubset(parent, child)))
        {
            return null;
        }

        return child;
    }

    private static bool GlobMatches(string pattern, string value)
    {
        return Match(pattern, 0, value, 0, new Dictionary<(int, int), bool>());
    }

    private static bool Match(
        string pattern,
        int patternIndex,
        string value,
        int valueIndex,
        Dictionary<(int, int), bool> memo)
    {
        if (!memo.TryGetValue((patternIndex, valueIndex), out bool matched))
        {
            matched = MatchCore(pattern, patternIndex, value, valueIndex, memo);
            memo[(patternIndex, valueIndex)] = matched;
        }

        return matched;
    }

    private static bool MatchCore(
        string pattern,
        int patternIndex,
        string value,
        int valueIndex,
        Dictionary<(int, int), bool> memo)
    {
        if (patternIndex == pattern.Length)
        {
            return valueIndex == value.Length;
        }

        if (pattern[patternIndex] == '*')
        {
            return Match(pattern, patternIndex + 1, value, valueIndex, memo)
                || (valueIndex < value.Length
                    && Match(pattern, patternIndex, value, valueIndex + 1, memo));
        }

        if (valueIndex == value.Length)
        {
            return false;
        }

        if (pattern[patternIndex] == '?' || pattern[patternIndex] == value[valueIndex])
        {
            return Match(pattern, patternIndex + 1, value, valueIndex + 1, memo);
        }

        return false;
    }

    private static bool IsSubset(string specific, string general)
    {
        return Subset(specific, 0, general, 0, new Dictionary<(int, int), bool>());
    }

    private static bool Subset(
        string specific,
        int specificIndex,
        string general,
        int generalIndex,
        Dictionary<(int, int), bool> memo)
    {
        if (!memo.TryGetValue((specificIndex, generalIndex), out bool subset))
        {
            subset = SubsetCore(specific, specificIndex, general, generalIndex, memo);
            memo[(specificIndex, generalIndex)] = subset;
        }

        return subset;
    }

    private static bool SubsetCore(
        string specific,
        int specificIndex,
        string general,
        int generalIndex,
        Dictionary<(int, int), bool> memo)
    {
        if (generalIndex < general.Length && general[generalIndex] == '*')
        {
            if (Subset(specific, specificIndex, general, generalIndex + 1, memo))
            {
                return true;
            }

            if (specificIndex == specific.Length)
            {
                return false;
            }

            if (specific[specificIndex] == '*')
            {
                return Subset(specific, specificIndex + 1, general, generalIndex, memo);
            }

            return Subset(specific, specificIndex + 1, general, generalIndex, memo);
        }

        if (specificIndex == specific.Length)
        {
            return generalIndex == general.Length
                || (general[generalIndex] == '*'
                    && Subset(specific, specificIndex, general, generalIndex + 1, memo));
        }

        if (generalIndex == general.Length)
        {
            return specific[specificIndex] == '*'
                && Subset(specific, specificIndex + 1, general, generalIndex, memo);
        }

        if (specific[specificIndex] == '*')
        {
            return false;
        }

        char expected = general[generalIndex];
        char actual = specific[specificIndex];
        if (expected == '?' && (actual == '?' || IsLiteral(actual)))
        {
            return Subset(specific, specificIndex + 1, general, generalIndex + 1, memo);
        }

        if (expected == actual)
        {
            return Subset(specific, specificIndex + 1, general, generalIndex + 1, memo);
        }

        return false;
    }

    private static bool IsLiteral(char value) => value is not '?' and not '*';

    private static string? Clean(string? segment)
    {
        return string.IsNullOrWhiteSpace(segment) ? null : segment.Trim().ToUpperInvariant();
    }

    private static string Show(string? segment) => segment ?? AnySegment;

    private static void AddIfInvalid(
        List<WbsRuleProblem> problems,
        string? segment,
        int length,
        Func<char, bool> isAllowed,
        WbsRuleProblem problem)
    {
        if (!IsSegment(segment, length, isAllowed))
        {
            problems.Add(problem);
        }
    }

    /// <summary>
    /// A segment fits when it uses allowed characters and can match a value of exactly
    /// <paramref name="length"/> characters: <c>?</c> counts as one, <c>*</c> as zero or more.
    /// </summary>
    private static bool IsSegment(string? segment, int length, Func<char, bool> isAllowed)
    {
        if (segment is null)
        {
            return true;
        }

        if (segment.Length == 0 || !segment.All(ch => ch is '?' or '*' || isAllowed(ch)))
        {
            return false;
        }

        int fixedCharacters = segment.Count(ch => ch != '*');
        return segment.Contains('*') ? fixedCharacters <= length : fixedCharacters == length;
    }

    private static bool IsLetter(char value) => value is >= 'A' and <= 'Z';

    private static bool IsDigit(char value) => value is >= '0' and <= '9';

    private static bool IsLetterOrDigit(char value) => IsLetter(value) || IsDigit(value);
}
