using System;
using System.Collections.Generic;
using UnityEngine;

// Grid rules of the paths, free of scenes and tilemaps so they can be tested on their own.
// One path piece lies on exactly one cell and joins the pieces on its four sides.
public static class PathPlanner
{
    // NE (+x), NW (+y), SW (-x), SE (-y). Bit 1 << index is that side in the Path_Connect tiles.
    public static readonly Vector2Int[] Directions =
    {
        new Vector2Int(1, 0), new Vector2Int(0, 1), new Vector2Int(-1, 0), new Vector2Int(0, -1)
    };

    public static int Opposite(int direction) => (direction + 2) % 4;

    // Open sides of the piece on cell: 1 NE, 2 NW, 4 SW, 8 SE.
    public static int Mask(Vector2Int cell, Func<Vector2Int, bool> isPath)
    {
        int mask = 0;
        for (int d = 0; d < Directions.Length; d++)
            if (isPath(cell + Directions[d])) mask |= 1 << d;
        return mask;
    }

    // A finger drag goes on to the cell now under it: one side step at a time, along the axis with more left
    // to go, so a fast swipe leaves no gaps and the cells stay joined. Going back over the last cell takes it
    // off again.
    public static void FollowTo(List<Vector2Int> cells, Vector2Int to)
    {
        if (cells.Count == 0)
        {
            cells.Add(to);
            return;
        }

        for (Vector2Int cell = cells[cells.Count - 1]; cell != to;)
        {
            Vector2Int left = to - cell;
            cell += Mathf.Abs(left.x) >= Mathf.Abs(left.y)
                ? new Vector2Int(Math.Sign(left.x), 0)
                : new Vector2Int(0, Math.Sign(left.y));

            if (cells.Count >= 2 && cells[cells.Count - 2] == cell) cells.RemoveAt(cells.Count - 1);
            else cells.Add(cell);
        }
    }

    // Cells a path may end on to reach a building: the one cell in front of the door, like a path piece is one cell.
    // Without a door, any cell along a side, corners left out since they touch no side.
    public static void EntryCells(Vector2Int origin, Vector2Int size, DoorSide door, int doorOffset, List<Vector2Int> cells)
    {
        cells.Clear();
        if (door != DoorSide.None)
        {
            int outward = (int)door - 1;
            int sideLength = outward == 0 || outward == 2 ? size.y : size.x;
            cells.Add(SideCell(origin, size, outward, Mathf.Clamp(doorOffset, 0, sideLength - 1)));
            return;
        }

        for (int outward = 0; outward < Directions.Length; outward++)
        {
            int sideLength = outward == 0 || outward == 2 ? size.y : size.x;
            for (int k = 0; k < sideLength; k++) cells.Add(SideCell(origin, size, outward, k));
        }
    }

    // The cell touching side outward of the footprint, k cells from that side's lower end.
    public static Vector2Int SideCell(Vector2Int origin, Vector2Int size, int outward, int k)
    {
        switch (outward)
        {
            case 0: return new Vector2Int(origin.x + size.x, origin.y + k);
            case 1: return new Vector2Int(origin.x + k, origin.y + size.y);
            case 2: return new Vector2Int(origin.x - 1, origin.y + k);
            default: return new Vector2Int(origin.x + k, origin.y - 1);
        }
    }

    // Side of the footprint an outside cell touches, the way out of the building towards it. -1 when it touches none.
    public static int OutwardOf(Vector2Int origin, Vector2Int size, Vector2Int cell)
    {
        bool alongY = cell.y >= origin.y && cell.y < origin.y + size.y;
        bool alongX = cell.x >= origin.x && cell.x < origin.x + size.x;
        if (alongY && cell.x == origin.x + size.x) return 0;
        if (alongX && cell.y == origin.y + size.y) return 1;
        if (alongY && cell.x == origin.x - 1) return 2;
        if (alongX && cell.y == origin.y - 1) return 3;
        return -1;
    }

    // Every path cell joined to one of the starts, each start included when it is a path.
    public static void Reachable(IEnumerable<Vector2Int> starts, Func<Vector2Int, bool> isPath, HashSet<Vector2Int> reached)
    {
        reached.Clear();
        var open = new Queue<Vector2Int>();
        foreach (Vector2Int start in starts)
        {
            if (!isPath(start) || !reached.Add(start)) continue;
            open.Enqueue(start);
        }

        while (open.Count > 0)
        {
            Vector2Int cell = open.Dequeue();
            foreach (Vector2Int step in Directions)
            {
                Vector2Int next = cell + step;
                if (isPath(next) && reached.Add(next)) open.Enqueue(next);
            }
        }
    }

    // Shortest walk over path cells from start to goal, both included. False when no path joins them.
    public static bool FindWalk(Vector2Int start, Vector2Int goal, Func<Vector2Int, bool> isPath, List<Vector2Int> walk)
    {
        walk.Clear();
        var from = new Dictionary<Vector2Int, Vector2Int> { [start] = start };
        var open = new Queue<Vector2Int>();
        open.Enqueue(start);

        while (open.Count > 0)
        {
            Vector2Int cell = open.Dequeue();
            if (cell == goal)
            {
                for (Vector2Int at = goal; ; at = from[at])
                {
                    walk.Add(at);
                    if (at == start) break;
                }
                walk.Reverse();
                return true;
            }

            foreach (Vector2Int step in Directions)
            {
                Vector2Int next = cell + step;
                if (from.ContainsKey(next) || !isPath(next)) continue;
                from[next] = cell;
                open.Enqueue(next);
            }
        }
        return false;
    }

    // Cheapest new path from any start to any goal over free cells, Dijkstra over cells and the way they were
    // entered so turns can cost extra. stepCost gives what entering a cell costs, below zero where no path may go.
    // The route runs from the start cell to the goal cell, both included. Starts are existing path, so a route
    // never runs over them again past its first cell. False when no goal is reachable within maxCost.
    public static bool FindRoute(IEnumerable<Vector2Int> starts, Func<Vector2Int, bool> isGoal, Func<Vector2Int, int> stepCost,
        int turnCost, int maxCost, List<Vector2Int> route)
    {
        route.Clear();
        var cost = new Dictionary<(Vector2Int, int), int>();
        var previous = new Dictionary<(Vector2Int, int), (Vector2Int, int)>();
        var startSet = new HashSet<Vector2Int>();
        var open = new CostQueue<(Vector2Int, int)>();

        foreach (Vector2Int start in starts)
        {
            if (!startSet.Add(start)) continue;
            var state = (start, -1);
            cost[state] = 0;
            open.Push(state, 0);
        }

        while (open.Count > 0)
        {
            (Vector2Int, int) state = open.Pop(out int here);
            if (here != cost[state]) continue;

            Vector2Int cell = state.Item1;
            if (isGoal(cell))
            {
                for ((Vector2Int, int) at = state; ; at = previous[at])
                {
                    route.Add(at.Item1);
                    if (!previous.ContainsKey(at)) break;
                }
                route.Reverse();
                return true;
            }

            for (int d = 0; d < Directions.Length; d++)
            {
                Vector2Int next = cell + Directions[d];
                if (startSet.Contains(next)) continue;
                int enter = stepCost(next);
                if (enter < 0) continue;

                int nextCost = here + enter + (state.Item2 >= 0 && state.Item2 != d ? turnCost : 0);
                if (nextCost > maxCost) continue;
                var nextState = (next, d);
                if (cost.TryGetValue(nextState, out int known) && known <= nextCost) continue;

                cost[nextState] = nextCost;
                previous[nextState] = state;
                open.Push(nextState, nextCost);
            }
        }
        return false;
    }

    // Small binary heap, .NET Standard 2.1 has no PriorityQueue.
    private class CostQueue<T>
    {
        private readonly List<(T item, int cost)> heap = new List<(T, int)>();

        public int Count => heap.Count;

        public void Push(T item, int cost)
        {
            heap.Add((item, cost));
            for (int i = heap.Count - 1; i > 0;)
            {
                int parent = (i - 1) / 2;
                if (heap[parent].cost <= heap[i].cost) break;
                (heap[parent], heap[i]) = (heap[i], heap[parent]);
                i = parent;
            }
        }

        public T Pop(out int cost)
        {
            (T item, int c) top = heap[0];
            int last = heap.Count - 1;
            heap[0] = heap[last];
            heap.RemoveAt(last);
            for (int i = 0; ;)
            {
                int left = i * 2 + 1, smallest = i;
                if (left < heap.Count && heap[left].cost < heap[smallest].cost) smallest = left;
                if (left + 1 < heap.Count && heap[left + 1].cost < heap[smallest].cost) smallest = left + 1;
                if (smallest == i) break;
                (heap[smallest], heap[i]) = (heap[i], heap[smallest]);
                i = smallest;
            }
            cost = top.c;
            return top.item;
        }
    }
}
