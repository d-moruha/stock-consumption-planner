using StockConsumptionPlanner.App.Features.WbsHierarchy.Shared;

namespace StockConsumptionPlanner.Tests.Features.WbsHierarchy;

public sealed class WbsTreeTests
{
    [Fact]
    public void LevelsPathsAndOrder_FollowParentsAndSortOrder()
    {
        WbsTree tree = new(
        [
            Node(1, null, "Main factory", 2),
            Node(2, null, "Served factories", 1),
            Node(3, 1, "Services", 1),
            Node(4, 3, "D0100", 1)
        ]);

        Assert.Equal(3, tree.LevelOf(4));
        Assert.Equal(["Main factory", "Services", "D0100"], tree.PathOf(4));
        Assert.Equal(3, tree.HeightOf(1));
        Assert.Equal([2, 1, 3, 4], tree.DepthFirst().Select(n => n.Id));
        Assert.Equal(new HashSet<int> { 1, 3, 4 }, tree.SubtreeOf(1));
    }

    [Fact]
    public void ValidateCreate_AllowsLevelFiveButNotSix()
    {
        WbsTree tree = Chain(5);

        Assert.Null(tree.ValidateCreate(4, "Level 5 sibling"));
        Assert.Equal(
            WbsHierarchyErrorCode.MaxDepthExceeded,
            tree.ValidateCreate(5, "Level 6")?.Code);
    }

    [Fact]
    public void ValidateCreate_ChecksNameAndParent()
    {
        WbsTree tree = new([Node(1, null, "Main factory"), Node(2, 1, "Services")]);

        Assert.Equal(WbsHierarchyErrorCode.Validation, tree.ValidateCreate(null, "  ")?.Code);
        Assert.Equal(
            WbsHierarchyErrorCode.Validation,
            tree.ValidateCreate(null, new string('x', WbsHierarchyRules.MaxNameLength + 1))?.Code);
        Assert.Equal(WbsHierarchyErrorCode.NotFound, tree.ValidateCreate(99, "Child")?.Code);
        Assert.Equal(
            WbsHierarchyErrorCode.DuplicateName,
            tree.ValidateCreate(null, " MAIN factory ")?.Code);
        Assert.Equal(WbsHierarchyErrorCode.DuplicateName, tree.ValidateCreate(1, "services")?.Code);
        Assert.Null(tree.ValidateCreate(2, "Services"));
    }

    [Fact]
    public void ValidateMove_ChecksSubtreeHeightAgainstTheLimit()
    {
        WbsTree tree = new(
        [
            .. ChainNodes(4),
            Node(10, null, "Other root"),
            Node(11, 10, "Moving"),
            Node(12, 11, "Moving child")
        ]);

        Assert.Null(tree.ValidateMove(11, 3));
        Assert.Equal(WbsHierarchyErrorCode.MaxDepthExceeded, tree.ValidateMove(11, 4)?.Code);
    }

    [Fact]
    public void ValidateMove_ToRootAllowsHeightFive()
    {
        WbsTree nested = new([Node(100, null, "Top"), .. ChainNodes(4, parentId: 100)]);
        WbsTree fullDepth = new([Node(50, null, "Other"), .. ChainNodes(5)]);

        Assert.Null(nested.ValidateMove(1, null));
        Assert.Null(fullDepth.ValidateMove(1, null));
        Assert.Equal(WbsHierarchyErrorCode.MaxDepthExceeded, fullDepth.ValidateMove(1, 50)?.Code);
    }

    [Fact]
    public void ValidateMove_IntoItselfOrDescendant_IsRejected()
    {
        WbsTree tree = Chain(3);

        Assert.Equal(WbsHierarchyErrorCode.MoveIntoOwnSubtree, tree.ValidateMove(1, 1)?.Code);
        Assert.Equal(WbsHierarchyErrorCode.MoveIntoOwnSubtree, tree.ValidateMove(1, 3)?.Code);
        Assert.Equal(WbsHierarchyErrorCode.NotFound, tree.ValidateMove(1, 42)?.Code);
    }

    [Fact]
    public void ValidateMove_RejectsSiblingNameClashAtTarget()
    {
        WbsTree tree = new(
        [
            Node(1, null, "A"),
            Node(2, null, "B"),
            Node(3, 1, "Services"),
            Node(4, 2, "SERVICES")
        ]);

        Assert.Equal(WbsHierarchyErrorCode.DuplicateName, tree.ValidateMove(3, 2)?.Code);
        Assert.Null(tree.ValidateMove(3, 1));
    }

    [Fact]
    public void ValidateRename_IgnoresTheNodeItself()
    {
        WbsTree tree = new([Node(1, null, "A"), Node(2, null, "B")]);

        Assert.Null(tree.ValidateRename(1, " a "));
        Assert.Equal(WbsHierarchyErrorCode.DuplicateName, tree.ValidateRename(1, "b")?.Code);
        Assert.Equal(WbsHierarchyErrorCode.NotFound, tree.ValidateRename(5, "C")?.Code);
    }

    [Fact]
    public void ValidateReorder_RequiresExactChildSet()
    {
        WbsTree tree = new([Node(1, null, "A"), Node(2, null, "B"), Node(3, 1, "C")]);

        Assert.Null(tree.ValidateReorder(null, [2, 1]));
        Assert.Equal(WbsHierarchyErrorCode.Validation, tree.ValidateReorder(null, [1])?.Code);
        Assert.Equal(WbsHierarchyErrorCode.Validation, tree.ValidateReorder(null, [1, 1])?.Code);
        Assert.Equal(WbsHierarchyErrorCode.Validation, tree.ValidateReorder(null, [1, 3])?.Code);
        Assert.Equal(WbsHierarchyErrorCode.Validation, tree.ValidateReorder(1, null)?.Code);
        Assert.Equal(WbsHierarchyErrorCode.NotFound, tree.ValidateReorder(9, [])?.Code);
    }

    private static WbsTree Chain(int depth) => new(ChainNodes(depth));

    private static List<WbsNodeSnapshot> ChainNodes(int depth, int? parentId = null)
    {
        List<WbsNodeSnapshot> nodes = [];
        int? parent = parentId;
        for (int id = 1; id <= depth; id++)
        {
            nodes.Add(Node(id, parent, $"Level {id}"));
            parent = id;
        }

        return nodes;
    }

    private static WbsNodeSnapshot Node(int id, int? parentId, string name, int sortOrder = 1)
    {
        return new WbsNodeSnapshot(id, parentId, name, sortOrder);
    }
}
