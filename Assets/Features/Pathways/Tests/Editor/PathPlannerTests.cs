using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public class PathPlannerTests
{
    private static Vector2Int C(int x, int y) => new Vector2Int(x, y);

    // Open ground in a box, minus the given cells.
    private static System.Func<Vector2Int, int> Ground(int size, params Vector2Int[] walls)
    {
        var blocked = new HashSet<Vector2Int>(walls);
        return cell => cell.x < 0 || cell.y < 0 || cell.x >= size || cell.y >= size || blocked.Contains(cell) ? -1 : 1;
    }

    private static void AssertJoined(List<Vector2Int> route)
    {
        for (int i = 1; i < route.Count; i++)
            Assert.That(Mathf.Abs(route[i].x - route[i - 1].x) + Mathf.Abs(route[i].y - route[i - 1].y), Is.EqualTo(1),
                $"cells {route[i - 1]} and {route[i]} are not side by side");
    }

    private static int Turns(List<Vector2Int> route)
    {
        int turns = 0;
        for (int i = 2; i < route.Count; i++)
            if (route[i] - route[i - 1] != route[i - 1] - route[i - 2]) turns++;
        return turns;
    }

    [Test]
    public void Mask_OpensTowardsNeighbouringPieces()
    {
        var paths = new HashSet<Vector2Int> { C(1, 0), C(0, -1) };
        // NE is +x (1), SE is -y (8).
        Assert.That(PathPlanner.Mask(C(0, 0), paths.Contains), Is.EqualTo(1 | 8));
        Assert.That(PathPlanner.Mask(C(5, 5), paths.Contains), Is.EqualTo(0));
    }

    [Test]
    public void FollowTo_KeepsEveryCellPassedAndFillsSkippedOnes()
    {
        var cells = new List<Vector2Int>();
        PathPlanner.FollowTo(cells, C(0, 0));
        PathPlanner.FollowTo(cells, C(1, 0));
        PathPlanner.FollowTo(cells, C(1, 1));
        Assert.That(cells, Is.EqualTo(new[] { C(0, 0), C(1, 0), C(1, 1) }), "the cells passed, not an L from end to end");

        // A fast swipe skips cells, the gap is filled with joined ones.
        PathPlanner.FollowTo(cells, C(4, 3));
        Assert.That(cells[cells.Count - 1], Is.EqualTo(C(4, 3)));
        Assert.That(cells, Has.Count.EqualTo(8));
        AssertJoined(cells);
    }

    [Test]
    public void FollowTo_GoingBackTakesTheLastCellOff()
    {
        var cells = new List<Vector2Int>();
        PathPlanner.FollowTo(cells, C(0, 0));
        PathPlanner.FollowTo(cells, C(3, 0));
        PathPlanner.FollowTo(cells, C(1, 0));
        Assert.That(cells, Is.EqualTo(new[] { C(0, 0), C(1, 0) }));
    }

    [Test]
    public void FindRoute_TakesTheShortestWayAroundAWall()
    {
        // A wall across x = 3 from y = 0 to 3, open above.
        var walls = new[] { C(3, 0), C(3, 1), C(3, 2), C(3, 3) };
        var route = new List<Vector2Int>();

        bool found = PathPlanner.FindRoute(new[] { C(0, 0) }, c => c == C(6, 0), Ground(10, walls), 0, 1000, route);

        Assert.That(found, Is.True);
        Assert.That(route[0], Is.EqualTo(C(0, 0)));
        Assert.That(route[route.Count - 1], Is.EqualTo(C(6, 0)));
        foreach (Vector2Int wall in walls) Assert.That(route, Has.No.Member(wall));
        // 6 across, 4 up and 4 back down past the wall.
        Assert.That(route.Count - 1, Is.EqualTo(14));
        AssertJoined(route);
    }

    [Test]
    public void FindRoute_TurnCostPrefersFewerTurns()
    {
        var route = new List<Vector2Int>();
        PathPlanner.FindRoute(new[] { C(0, 0) }, c => c == C(5, 5), Ground(10), 4, 1000, route);

        Assert.That(route.Count - 1, Is.EqualTo(10), "still a shortest route");
        Assert.That(Turns(route), Is.EqualTo(1), "a single corner instead of a staircase");
    }

    [Test]
    public void FindRoute_StartsFromTheNearestOfManyPieces()
    {
        var route = new List<Vector2Int>();
        var starts = new[] { C(0, 0), C(0, 1), C(0, 2), C(8, 8) };

        PathPlanner.FindRoute(starts, c => c == C(8, 5), Ground(10), 2, 1000, route);

        Assert.That(route[0], Is.EqualTo(C(8, 8)));
        Assert.That(route.Count - 1, Is.EqualTo(3));
    }

    [Test]
    public void FindRoute_NeverRunsBackOverTheNetwork()
    {
        // The network is a line along y = 0, the goal is beyond its far end.
        var starts = new List<Vector2Int>();
        for (int x = 0; x < 5; x++) starts.Add(C(x, 0));
        var route = new List<Vector2Int>();

        PathPlanner.FindRoute(starts, c => c == C(7, 0), Ground(10), 2, 1000, route);

        Assert.That(route[0], Is.EqualTo(C(4, 0)), "branches from the end piece nearest the goal");
        for (int i = 1; i < route.Count; i++) Assert.That(starts, Has.No.Member(route[i]));
    }

    [Test]
    public void FindRoute_FailsWhenTheGoalIsWalledInOrTooFar()
    {
        var walls = new[] { C(4, 5), C(6, 5), C(5, 4), C(5, 6) };
        var route = new List<Vector2Int>();

        Assert.That(PathPlanner.FindRoute(new[] { C(0, 0) }, c => c == C(5, 5), Ground(10, walls), 0, 1000, route), Is.False);
        Assert.That(route, Is.Empty);
        Assert.That(PathPlanner.FindRoute(new[] { C(0, 0) }, c => c == C(9, 9), Ground(10), 0, 10, route), Is.False,
            "18 steps do not fit in a cost of 10");
    }

    [Test]
    public void FindRoute_ReachesAnyOfSeveralGoals()
    {
        var goals = new HashSet<Vector2Int> { C(9, 0), C(2, 3) };
        var route = new List<Vector2Int>();

        PathPlanner.FindRoute(new[] { C(0, 0) }, goals.Contains, Ground(10), 0, 1000, route);

        Assert.That(route[route.Count - 1], Is.EqualTo(C(2, 3)));
    }

    [Test]
    public void FindRoute_DearGroundIsAvoidedWhenThereIsAWayAround()
    {
        // The direct row y = 0 is shore, dear to cross.
        System.Func<Vector2Int, int> cost = c =>
            c.x < 0 || c.y < 0 || c.x >= 10 || c.y >= 10 ? -1 : c.y == 0 && c.x > 0 && c.x < 6 ? 10 : 1;
        var route = new List<Vector2Int>();

        PathPlanner.FindRoute(new[] { C(0, 0) }, c => c == C(6, 0), cost, 0, 1000, route);

        for (int i = 1; i < route.Count - 1; i++) Assert.That(route[i].y, Is.Not.EqualTo(0));
    }

    [Test]
    public void Reachable_FollowsOnlyJoinedPieces()
    {
        var paths = new HashSet<Vector2Int> { C(0, 0), C(1, 0), C(2, 0), C(2, 1), C(5, 5), C(3, 2) };
        var reached = new HashSet<Vector2Int>();

        PathPlanner.Reachable(new[] { C(0, 0) }, paths.Contains, reached);

        Assert.That(reached, Is.EquivalentTo(new[] { C(0, 0), C(1, 0), C(2, 0), C(2, 1) }),
            "diagonal neighbours do not join, a loose piece is not reached");
    }

    [Test]
    public void FindWalk_IsTheShortestWayOverThePieces()
    {
        // A ring with a long and a short side.
        var paths = new HashSet<Vector2Int>();
        for (int x = 0; x <= 4; x++)
        {
            paths.Add(C(x, 0));
            paths.Add(C(x, 3));
        }
        for (int y = 0; y <= 3; y++)
        {
            paths.Add(C(0, y));
            paths.Add(C(4, y));
        }
        var walk = new List<Vector2Int>();

        Assert.That(PathPlanner.FindWalk(C(1, 0), C(4, 1), paths.Contains, walk), Is.True);
        Assert.That(walk, Is.EqualTo(new[] { C(1, 0), C(2, 0), C(3, 0), C(4, 0), C(4, 1) }));
        Assert.That(PathPlanner.FindWalk(C(1, 0), C(9, 9), paths.Contains, walk), Is.False);
    }

    [Test]
    public void EntryCells_DoorGivesTheOneCellInFrontOfIt()
    {
        var cells = new List<Vector2Int>();
        // 3x2 footprint at (10, 10), door on the SE side (-y), one cell in from the lower end.
        PathPlanner.EntryCells(C(10, 10), C(3, 2), DoorSide.SouthEast, 1, cells);
        Assert.That(cells, Is.EqualTo(new[] { C(11, 9) }));

        // The hotel's door on its SW side (-x), two cells up: one cell further left on screen than offset 1.
        PathPlanner.EntryCells(C(0, 0), C(4, 7), DoorSide.SouthWest, 2, cells);
        Assert.That(cells, Is.EqualTo(new[] { C(-1, 2) }));
    }

    [Test]
    public void EntryCells_DoorAtTheFarEndStaysOnItsSide()
    {
        var cells = new List<Vector2Int>();
        PathPlanner.EntryCells(C(0, 0), C(2, 2), DoorSide.NorthEast, 5, cells);

        Assert.That(cells, Is.EqualTo(new[] { C(2, 1) }), "the offset is clamped to the last cell of the side");
    }

    [Test]
    public void EntryCells_WithoutDoorEveryCellAlongTheSidesButNoCorners()
    {
        var cells = new List<Vector2Int>();
        PathPlanner.EntryCells(C(0, 0), C(2, 3), DoorSide.None, 0, cells);

        Assert.That(cells, Has.Count.EqualTo(2 * (2 + 3)));
        Assert.That(cells, Has.No.Member(C(-1, -1)));
        Assert.That(cells, Has.No.Member(C(2, 3)));
        foreach (Vector2Int cell in cells)
            Assert.That(PathPlanner.OutwardOf(C(0, 0), C(2, 3), cell), Is.GreaterThanOrEqualTo(0));
    }

    [Test]
    public void OutwardOf_NamesTheSideTouched()
    {
        Vector2Int origin = C(0, 0), size = C(2, 2);
        Assert.That(PathPlanner.OutwardOf(origin, size, C(2, 0)), Is.EqualTo(0));
        Assert.That(PathPlanner.OutwardOf(origin, size, C(1, 2)), Is.EqualTo(1));
        Assert.That(PathPlanner.OutwardOf(origin, size, C(-1, 1)), Is.EqualTo(2));
        Assert.That(PathPlanner.OutwardOf(origin, size, C(0, -1)), Is.EqualTo(3));
        Assert.That(PathPlanner.OutwardOf(origin, size, C(2, 2)), Is.EqualTo(-1), "a corner touches no side");
    }

    [Test]
    public void Settings_DefaultsAreValid()
    {
        var settings = ScriptableObject.CreateInstance<PathSettings>();
        try
        {
            Assert.That(settings.Validate(), Is.Empty);
            settings.stepCost = 0;
            Assert.That(settings.Validate(), Is.Not.Empty);
        }
        finally
        {
            Object.DestroyImmediate(settings);
        }
    }

    [Test]
    public void Pieces_UseSlovakPlurals()
    {
        Assert.That(PathToolUI.Pieces(1), Is.EqualTo("1 diel"));
        Assert.That(PathToolUI.Pieces(3), Is.EqualTo("3 diely"));
        Assert.That(PathToolUI.Pieces(5), Is.EqualTo("5 dielov"));
        Assert.That(PathToolUI.Pieces(0), Is.EqualTo("0 dielov"));
    }
}
