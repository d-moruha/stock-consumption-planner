namespace StockConsumptionPlanner.App.Features.WbsHierarchy.Shared;

public sealed record WbsNodeSnapshot(int Id, int? ParentId, string Name, int SortOrder);

/// <summary>In-memory view of the hierarchy: levels, paths, and structural validation.</summary>
public sealed class WbsTree
{
    private static readonly IReadOnlyList<WbsNodeSnapshot> NoChildren = [];

    private readonly Dictionary<int, WbsNodeSnapshot> _nodes;
    private readonly Dictionary<int, List<WbsNodeSnapshot>> _children;
    private readonly List<WbsNodeSnapshot> _roots;

    public WbsTree(IEnumerable<WbsNodeSnapshot> nodes)
    {
        ArgumentNullException.ThrowIfNull(nodes);

        _nodes = nodes.ToDictionary(node => node.Id);
        _children = _nodes.Values
            .Where(node => node.ParentId is not null)
            .GroupBy(node => node.ParentId!.Value)
            .ToDictionary(group => group.Key, group => Ordered(group));
        _roots = Ordered(_nodes.Values.Where(node => node.ParentId is null));
    }

    public int Count => _nodes.Count;

    public static string NormalizeName(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return name.Trim().ToUpperInvariant();
    }

    public bool Contains(int id) => _nodes.ContainsKey(id);

    public WbsNodeSnapshot Get(int id) => _nodes[id];

    public IReadOnlyList<WbsNodeSnapshot> ChildrenOf(int? parentId)
    {
        if (parentId is null)
        {
            return _roots;
        }

        return _children.TryGetValue(parentId.Value, out List<WbsNodeSnapshot>? children)
            ? children
            : NoChildren;
    }

    public int LevelOf(int id) => Ancestry(id).Count;

    public int HeightOf(int id)
    {
        IReadOnlyList<WbsNodeSnapshot> children = ChildrenOf(id);
        return children.Count == 0 ? 1 : 1 + children.Max(child => HeightOf(child.Id));
    }

    public IReadOnlyList<string> PathOf(int id)
    {
        return Ancestry(id).Select(node => node.Name).ToList();
    }

    public IReadOnlyList<WbsNodeSnapshot> AncestryOf(int id) => Ancestry(id);

    public IReadOnlySet<int> SubtreeOf(int id)
    {
        HashSet<int> subtree = [];
        Stack<int> pending = new([id]);
        while (pending.Count > 0)
        {
            int current = pending.Pop();
            if (subtree.Add(current))
            {
                foreach (WbsNodeSnapshot child in ChildrenOf(current))
                {
                    pending.Push(child.Id);
                }
            }
        }

        return subtree;
    }

    public IReadOnlyList<WbsNodeSnapshot> DepthFirst()
    {
        List<WbsNodeSnapshot> ordered = new(_nodes.Count);
        AppendDepthFirst(null, ordered);
        return ordered;
    }

    public WbsHierarchyError? ValidateCreate(int? parentId, string? name)
    {
        if (ValidateName(name) is WbsHierarchyError nameError)
        {
            return nameError;
        }

        if (parentId is int parent)
        {
            if (!Contains(parent))
            {
                return WbsHierarchyError.NodeNotFound(parent);
            }

            if (LevelOf(parent) >= WbsHierarchyRules.MaxDepth)
            {
                return WbsHierarchyError.MaxDepthExceeded();
            }
        }

        return IsNameTaken(parentId, name!, exceptId: null)
            ? WbsHierarchyError.DuplicateName(name!.Trim())
            : null;
    }

    public WbsHierarchyError? ValidateRename(int id, string? name)
    {
        if (!Contains(id))
        {
            return WbsHierarchyError.NodeNotFound(id);
        }

        if (ValidateName(name) is WbsHierarchyError nameError)
        {
            return nameError;
        }

        return IsNameTaken(Get(id).ParentId, name!, exceptId: id)
            ? WbsHierarchyError.DuplicateName(name!.Trim())
            : null;
    }

    public WbsHierarchyError? ValidateMove(int id, int? newParentId)
    {
        if (!Contains(id))
        {
            return WbsHierarchyError.NodeNotFound(id);
        }

        int parentLevel = 0;
        if (newParentId is int parent)
        {
            if (!Contains(parent))
            {
                return WbsHierarchyError.NodeNotFound(parent);
            }

            if (SubtreeOf(id).Contains(parent))
            {
                return WbsHierarchyError.MoveIntoOwnSubtree();
            }

            parentLevel = LevelOf(parent);
        }

        if (parentLevel + HeightOf(id) > WbsHierarchyRules.MaxDepth)
        {
            return WbsHierarchyError.MaxDepthExceeded();
        }

        WbsNodeSnapshot node = Get(id);
        return IsNameTaken(newParentId, node.Name, exceptId: id)
            ? WbsHierarchyError.DuplicateName(node.Name)
            : null;
    }

    public WbsHierarchyError? ValidateReorder(int? parentId, IReadOnlyList<int>? childIds)
    {
        if (parentId is int parent && !Contains(parent))
        {
            return WbsHierarchyError.NodeNotFound(parent);
        }

        IReadOnlyList<WbsNodeSnapshot> children = ChildrenOf(parentId);
        bool sameSet = childIds is not null
            && childIds.Count == children.Count
            && childIds.Distinct().Count() == childIds.Count
            && children.All(child => childIds.Contains(child.Id));
        return sameSet
            ? null
            : WbsHierarchyError.Validation(
                "Child ids must list every child of the parent exactly once.");
    }

    public bool CanMoveTo(int id, int? newParentId) => ValidateMove(id, newParentId) is null;

    private static WbsHierarchyError? ValidateName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return WbsHierarchyError.Validation("Node name is required.");
        }

        return name.Trim().Length > WbsHierarchyRules.MaxNameLength
            ? WbsHierarchyError.Validation(
                $"Node name must be at most {WbsHierarchyRules.MaxNameLength} characters.")
            : null;
    }

    private static List<WbsNodeSnapshot> Ordered(IEnumerable<WbsNodeSnapshot> nodes)
    {
        return nodes.OrderBy(node => node.SortOrder).ThenBy(node => node.Id).ToList();
    }

    private bool IsNameTaken(int? parentId, string name, int? exceptId)
    {
        string normalized = NormalizeName(name);
        return ChildrenOf(parentId).Any(sibling =>
            sibling.Id != exceptId
            && string.Equals(NormalizeName(sibling.Name), normalized, StringComparison.Ordinal));
    }

    private List<WbsNodeSnapshot> Ancestry(int id)
    {
        List<WbsNodeSnapshot> ancestry = [];
        int? current = id;
        while (current is int currentId)
        {
            if (ancestry.Count > _nodes.Count)
            {
                throw new InvalidOperationException("The WBS hierarchy contains a cycle.");
            }

            WbsNodeSnapshot node = _nodes[currentId];
            ancestry.Add(node);
            current = node.ParentId;
        }

        ancestry.Reverse();
        return ancestry;
    }

    private void AppendDepthFirst(int? parentId, List<WbsNodeSnapshot> ordered)
    {
        foreach (WbsNodeSnapshot child in ChildrenOf(parentId))
        {
            ordered.Add(child);
            AppendDepthFirst(child.Id, ordered);
        }
    }
}
