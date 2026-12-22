using System.Collections;
using System.Collections.Generic;
using ResortEmpire.Presentation;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Tilemaps;

// The paths on the islands. One piece lies on exactly one cell of the build grid and joins the pieces on its
// four sides, its tile is picked from them. The player lays and erases pieces, they are saved with the buildings.
//
// Each harbor has a fixed first piece where its pier meets the land. A building is reached when a piece joined to
// a harbor lies in front of its door, or anywhere along its sides when it has no door. Nothing is built over a path.
//
// Saves from before the player built paths hold none. For those the paths are laid once the way the game used to:
// from the harbors to every building, the cheapest way over free ground. The result is saved and is the
// player's from then on.
//
// A building no path reaches is tinted red, and a short error notice says so when a reached one gets cut off.
public class PathNetwork : MonoBehaviour
{
    private static readonly ProfilerMarker RefreshMarker = new ProfilerMarker("PathNetwork.Refresh");

    [SerializeField] private BuildGrid grid;
    [SerializeField] private Tilemap pathLayer;
    [SerializeField] private PathSettings settings;

    //Index is the mask of open sides: 1 NE, 2 NW, 4 SW, 8 SE. Each tile covers one cell
    [SerializeField] private TileBase[] connectTiles = new TileBase[16];

    //Ground a path may cross, jungle and water are left out
    [SerializeField] private TileCategory[] walkableTiles;

    //Ground paths may cross but suggested ones keep off, like the shore where piers meet the land
    [SerializeField] private TileCategory[] landingTiles = new TileCategory[0];

    //The island tilemaps, paths stay inside their bounds
    [SerializeField] private Tilemap[] area;

    //Multiplies the art of a building no path reaches, its door is blocked or cut off from the harbor
    [SerializeField] private Color blockedTint = new Color(1f, .45f, .45f, 1f);

    //Error notice shown when a building gets cut off. {0} is the building's name
    [SerializeField] private NoticeStack errorNotices;
    [SerializeField] private string doorBlockedText = "{0}: vchod je zablokovaný";
    [SerializeField] private string noRouteText = "{0}: chýba cesta";
    [SerializeField] private bool logTimings;

    //Smoke an erased piece sinks into, the one buildings get when demolished
    [SerializeField] private RemovalEffect removalEffect;

    private int xMin, yMin, width, height;
    private bool ready;

    //Terrain, landmarks and locks. Worked out again only when an island opens
    private bool[] baseWalkable;
    private bool[] shore;
    private bool baseDirty = true;

    //Pieces the player laid, saved
    private readonly HashSet<Vector2Int> cells = new HashSet<Vector2Int>();

    //First piece of each harbor, never saved or erased, and the side it opens towards the pier
    private readonly Dictionary<Harbor, Vector2Int> harborRoots = new Dictionary<Harbor, Vector2Int>();
    private readonly Dictionary<Vector2Int, int> rootOpen = new Dictionary<Vector2Int, int>();

    //Each harbor's pier down its middle, from the sea end where guests step on and off the boat to the land end
    private readonly Dictionary<Harbor, (Vector3 sea, Vector3 land)> piers = new Dictionary<Harbor, (Vector3, Vector3)>();

    //Pieces joined to a harbor, and the piece each reached building is entered from
    private readonly HashSet<Vector2Int> reached = new HashSet<Vector2Int>();
    private readonly Dictionary<PlacedBuilding, Vector2Int> buildingEntries = new Dictionary<PlacedBuilding, Vector2Int>();
    private readonly Dictionary<Vector2Int, int> entryOpen = new Dictionary<Vector2Int, int>();

    //Tiles on screen now, so a refresh only touches tiles that change
    private readonly Dictionary<Vector2Int, int> drawn = new Dictionary<Vector2Int, int>();
    private readonly Dictionary<Vector2Int, int> wanted = new Dictionary<Vector2Int, int>();
    private readonly List<Vector2Int> cellBuffer = new List<Vector2Int>();

    private readonly HashSet<PlacedBuilding> blocked = new HashSet<PlacedBuilding>();
    private readonly HashSet<PlacedBuilding> nowBlocked = new HashSet<PlacedBuilding>();
    private readonly HashSet<PlacedBuilding> doorCovered = new HashSet<PlacedBuilding>();
    private readonly HashSet<PlacedBuilding> connectedBefore = new HashSet<PlacedBuilding>();
    private readonly Dictionary<SpriteRenderer, Color> originalColors = new Dictionary<SpriteRenderer, Color>();
    private readonly List<SpriteRenderer> spriteBuffer = new List<SpriteRenderer>();

    private readonly List<Vector2Int> entryBuffer = new List<Vector2Int>();
    private readonly List<Vector2Int> walkBuffer = new List<Vector2Int>();

    //Pieces still hopping in, with the time their hop starts
    private readonly Dictionary<Vector2Int, float> hops = new Dictionary<Vector2Int, float>();
    private readonly List<Vector2Int> hopBuffer = new List<Vector2Int>();
    private Coroutine hopping;

    private bool needsLegacyLayout;
    private bool needsDoorCheck = true;
    private bool firstRefresh = true;
    private int pathRevision;
    private int lastSignature;
    private bool forceRefresh = true;

    // Goes up every time the paths change, so routes worked out before can be dropped.
    public int Version { get; private set; }

    public PathSettings Settings => settings;

    // Pieces the player laid.
    public IReadOnlyCollection<Vector2Int> Cells => cells;

    // A piece lies here, laid by the player or a harbor's first one.
    public bool IsPath(Vector2Int cell) => cells.Contains(cell) || rootOpen.ContainsKey(cell);

    // The player may erase only what they laid.
    public bool CanErase(Vector2Int cell) => cells.Contains(cell);

    // Ground a new piece may go on: walkable, open, not under a building, ruin or jungle. True on a path too.
    public bool CanLay(Vector2Int cell)
    {
        int index = IndexOf(cell);
        if (index < 0 || !baseWalkable[index]) return false;
        return ReferenceEquals(grid.GetOccupant(cell), null) && !grid.TryGetObstacle(cell, out _);
    }

    public bool IsConnected(PlacedBuilding building) => building != null && buildingEntries.ContainsKey(building);

    public bool IsBlocked(PlacedBuilding building) => blocked.Contains(building);

    public TileBase TileFor(int mask) => connectTiles[mask & 15];

    private void Start()
    {
        BoundsInt bounds = area[0].cellBounds;
        foreach (Tilemap tilemap in area)
        {
            BoundsInt b = tilemap.cellBounds;
            bounds.SetMinMax(Vector3Int.Min(bounds.min, b.min), Vector3Int.Max(bounds.max, b.max));
        }
        xMin = bounds.xMin;
        yMin = bounds.yMin;
        width = bounds.size.x;
        height = bounds.size.y;
        baseWalkable = new bool[width * height];
        shore = new bool[width * height];
        RebuildBase();

        foreach (string problem in settings.Validate())
            Debug.LogWarning($"[PathNetwork] {problem}", settings);

        // A landmark added in an update may now stand where a saved piece was, that piece is dropped.
        BuildingManager manager = BuildingManager.Instance;
        foreach (Vector2Int cell in manager.SavedPaths)
        {
            if (!CanLay(cell)) continue;
            cells.Add(cell);
            grid.SetPath(cell, true);
        }
        needsLegacyLayout = !manager.PathsLaid;

        pathLayer.ClearAllTiles();
        ready = true;

        manager.Changed += OnLayoutChanged;
        if (IslandProgress.Instance != null) IslandProgress.Instance.Changed += OnIslandsChanged;
        if (HarborManager.Instance != null) HarborManager.Instance.Changed += OnLayoutChanged;
        enabled = true;
    }

    private void OnDestroy()
    {
        if (BuildingManager.Instance != null) BuildingManager.Instance.Changed -= OnLayoutChanged;
        if (IslandProgress.Instance != null) IslandProgress.Instance.Changed -= OnIslandsChanged;
        if (HarborManager.Instance != null) HarborManager.Instance.Changed -= OnLayoutChanged;
    }

    // Many changes in one frame end in a single refresh in LateUpdate, then the component sleeps.
    private void OnLayoutChanged() => enabled = true;

    private void OnIslandsChanged()
    {
        baseDirty = true;
        forceRefresh = true;
        enabled = true;
    }

    private void LateUpdate()
    {
        enabled = false;
        if (!ready) return;

        if (baseDirty) RebuildBase();
        UpdateHarborRoots();
        if (needsLegacyLayout && harborRoots.Count > 0) LayLegacyPaths();
        if (needsDoorCheck && harborRoots.Count > 0) JoinMovedDoors();

        // Hiring or an upgrade also raise Changed, but leave every path where it was.
        int signature = LayoutSignature();
        if (forceRefresh || signature != lastSignature)
        {
            lastSignature = signature;
            forceRefresh = false;

            float start = Time.realtimeSinceStartup;
            using (RefreshMarker.Auto())
                Refresh();
            if (logTimings)
                Debug.Log($"[PathNetwork] {cells.Count} pieces, {reached.Count} joined, {blocked.Count} blocked, {(Time.realtimeSinceStartup - start) * 1000f:0.00} ms");
        }
        TintBlocked();
    }

    // Lays a piece on every cell that can take one, each hopping in after the one before. Returns how many are new.
    public int Lay(IReadOnlyList<Vector2Int> route)
    {
        int added = 0;
        foreach (Vector2Int cell in route)
        {
            if (IsPath(cell) || !CanLay(cell)) continue;
            cells.Add(cell);
            grid.SetPath(cell, true);
            Hop(cell, added * settings.layStagger);
            added++;
        }
        if (added > 0) PathsEdited();
        return added;
    }

    // Takes away the player's pieces on these cells, each sinking into smoke. Returns how many went.
    public int Erase(IReadOnlyList<Vector2Int> route)
    {
        int removed = 0;
        foreach (Vector2Int cell in route)
        {
            if (!cells.Remove(cell)) continue;
            hops.Remove(cell);
            removed++;
            // A harbor's first piece on the same cell stays, so nothing sinks there.
            if (rootOpen.ContainsKey(cell)) continue;
            PlayRemoval(cell);
            grid.SetPath(cell, false);
        }
        if (removed > 0) PathsEdited();
        return removed;
    }

    private void PathsEdited()
    {
        pathRevision++;
        BuildingManager.Instance.WritePaths(cells);
        enabled = true;
    }

    // Open sides of the piece on a cell as it is drawn, extra cells counting as path too, for previews.
    public int MaskWith(Vector2Int cell, ICollection<Vector2Int> extra)
    {
        int mask = PathPlanner.Mask(cell, c => IsPath(c) || (extra != null && extra.Contains(c)));
        if (rootOpen.TryGetValue(cell, out int root)) mask |= root;
        if (entryOpen.TryGetValue(cell, out int entry)) mask |= entry;
        return mask;
    }

    // The cheapest new path from the paths joined to a harbor to the building's door, over free ground.
    // route holds only the cells to lay. False when the building is reached already (joined) or no way is short enough.
    public bool TrySuggest(PlacedBuilding building, List<Vector2Int> route, out bool joined)
    {
        route.Clear();
        joined = false;
        if (!ready || building == null || building.Definition.IsDecoration) return false;

        BuildingDefinition definition = building.Definition;
        PathPlanner.EntryCells(building.Origin, definition.size, definition.doorSide, definition.doorOffset, entryBuffer);
        foreach (Vector2Int entry in entryBuffer)
        {
            if (!reached.Contains(entry)) continue;
            joined = true;
            return false;
        }
        if (reached.Count == 0) return false;

        var goals = new HashSet<Vector2Int>(entryBuffer);
        if (!PathPlanner.FindRoute(reached, goals.Contains, SuggestionCost, settings.turnCost, settings.MaxRouteCost, walkBuffer))
            return false;

        foreach (Vector2Int cell in walkBuffer)
            if (!IsPath(cell)) route.Add(cell);
        return route.Count > 0;
    }

    // What laying a piece on a cell costs a suggested route, -1 where none may go. A loose piece costs
    // the least, the route reuses it.
    private int SuggestionCost(Vector2Int cell)
    {
        if (IsPath(cell)) return 1;
        if (!CanLay(cell)) return -1;
        return settings.stepCost + (shore[IndexOf(cell)] ? settings.shoreCost : 0);
    }

    // Saves from before hand-built paths: every building gets the cheapest path from the network so far,
    // the nearest first, as the game laid them on its own. Laid once, then saved like any other.
    private void LayLegacyPaths()
    {
        needsLegacyLayout = false;
        var waiting = new List<PlacedBuilding>();
        foreach (PlacedBuilding building in BuildingManager.Instance.Placed)
            if (building != null && !building.Definition.IsDecoration) waiting.Add(building);

        var goals = new Dictionary<Vector2Int, PlacedBuilding>();
        var route = new List<Vector2Int>();
        int laid = 0;
        while (waiting.Count > 0)
        {
            PathPlanner.Reachable(rootOpen.Keys, IsPath, reached);
            goals.Clear();
            for (int i = waiting.Count - 1; i >= 0; i--)
            {
                BuildingDefinition definition = waiting[i].Definition;
                PathPlanner.EntryCells(waiting[i].Origin, definition.size, definition.doorSide, definition.doorOffset, entryBuffer);
                bool joined = false;
                foreach (Vector2Int entry in entryBuffer)
                {
                    if (reached.Contains(entry)) joined = true;
                    else goals[entry] = waiting[i];
                }
                if (joined) waiting.RemoveAt(i);
            }
            if (waiting.Count == 0 || goals.Count == 0) break;

            // Old saves keep their buildings however far they are, so there is no length limit here.
            if (!PathPlanner.FindRoute(reached, goals.ContainsKey, SuggestionCost, settings.turnCost, int.MaxValue / 2, route)) break;

            PlacedBuilding target = goals[route[route.Count - 1]];
            foreach (Vector2Int cell in route)
            {
                if (IsPath(cell)) continue;
                cells.Add(cell);
                grid.SetPath(cell, true);
                laid++;
            }
            waiting.Remove(target);
        }

        BuildingManager.Instance.WritePaths(cells);
        pathRevision++;
        Debug.Log($"[PathNetwork] Save had no paths, laid {laid} pieces for the buildings on it.");
    }

    // Once per load: a door moved by an update to its building's data may now be a cell beside the path
    // that used to reach it. That one piece is laid, so the building stays reached.
    private void JoinMovedDoors()
    {
        needsDoorCheck = false;
        PathPlanner.Reachable(rootOpen.Keys, IsPath, reached);

        int laid = 0;
        foreach (PlacedBuilding building in BuildingManager.Instance.Placed)
        {
            if (building == null || building.Definition.doorSide == DoorSide.None) continue;
            BuildingDefinition definition = building.Definition;
            PathPlanner.EntryCells(building.Origin, definition.size, definition.doorSide, definition.doorOffset, entryBuffer);
            Vector2Int door = entryBuffer[0];
            if (reached.Contains(door) || !CanLay(door)) continue;

            foreach (Vector2Int step in PathPlanner.Directions)
            {
                if (!reached.Contains(door + step)) continue;
                cells.Add(door);
                grid.SetPath(door, true);
                reached.Add(door);
                laid++;
                break;
            }
        }
        if (laid == 0) return;

        BuildingManager.Instance.WritePaths(cells);
        pathRevision++;
        Debug.Log($"[PathNetwork] Joined {laid} moved doors to the paths beside them.");
    }

    // Ground, landmarks and locks. Scanned on load and when an island opens, buildings and jungle are read live.
    private void RebuildBase()
    {
        baseDirty = false;
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                var cell = new Vector2Int(x + xMin, y + yMin);
                TileCategory category = grid.GetTerrainCategory(cell);
                int index = x + y * width;
                shore[index] = Contains(landingTiles, category);
                baseWalkable[index] = (shore[index] || Contains(walkableTiles, category)) &&
                                      !grid.IsBlocked(cell) && !grid.IsLocked(cell);
            }
        }
    }

    private static bool Contains(TileCategory[] categories, TileCategory category)
    {
        if (category == null) return false;
        for (int i = 0; i < categories.Length; i++)
            if (categories[i] == category) return true;
        return false;
    }

    private int IndexOf(Vector2Int cell)
    {
        int x = cell.x - xMin;
        int y = cell.y - yMin;
        if (x < 0 || y < 0 || x >= width || y >= height) return -1;
        return x + y * width;
    }

    private int LayoutSignature()
    {
        unchecked
        {
            int hash = 17;
            IReadOnlyList<PlacedBuilding> placed = BuildingManager.Instance.Placed;
            for (int i = 0; i < placed.Count; i++)
            {
                PlacedBuilding building = placed[i];
                hash = hash * 31 + building.Origin.x;
                hash = hash * 31 + building.Origin.y;
                hash = hash * 31 + building.Definition.size.x;
                hash = hash * 31 + building.Definition.size.y;
                hash = hash * 31 + (building.Definition.IsDecoration ? 1 : 2);
            }
            hash = hash * 31 + grid.ObstacleCellCount;
            hash = hash * 31 + pathRevision;
            foreach (Vector2Int root in rootOpen.Keys) hash = hash * 31 + root.GetHashCode();
            return hash;
        }
    }

    // A harbor keeps its first piece as long as the cell stays open, so the player's paths stay joined to it.
    private void UpdateHarborRoots()
    {
        if (HarborManager.Instance == null) return;

        bool changed = false;
        var stale = new List<Harbor>();
        foreach (KeyValuePair<Harbor, Vector2Int> root in harborRoots)
            if (root.Key == null || !CanLay(root.Value)) stale.Add(root.Key);
        foreach (Harbor harbor in stale)
        {
            RemoveRoot(harborRoots[harbor]);
            harborRoots.Remove(harbor);
            piers.Remove(harbor);
            changed = true;
        }

        foreach (Harbor harbor in HarborManager.Instance.Harbors)
        {
            if (harbor == null || harborRoots.ContainsKey(harbor)) continue;
            bool alongPier = TryPierEnd(harbor, out Vector2Int cell, out int towardsPier);
            if (!alongPier && !TryNearestCell(harbor, out cell, out towardsPier))
                continue;
            harborRoots[harbor] = cell;
            if (alongPier) piers[harbor] = PierLine(harbor, cell);
            else piers.Remove(harbor);
            rootOpen[cell] = 1 << towardsPier;
            grid.SetPath(cell, true);
            changed = true;
        }
        if (changed) pathRevision++;
    }

    private void RemoveRoot(Vector2Int cell)
    {
        rootOpen.Remove(cell);
        if (!cells.Contains(cell)) grid.SetPath(cell, false);
    }

    // The pier lies along the grid's x axis, a mirrored one along y. The first piece lies just past the pier's end
    // in line with it, or further out over water. Of the two ends, the one with land closer wins.
    private bool TryPierEnd(Harbor harbor, out Vector2Int cell, out int towardsPier)
    {
        cell = default;
        towardsPier = 0;
        Vector2 middle = FractionalCell(harbor.Center);
        int axis = harbor.Mirrored ? 1 : 0;
        int across = 1 - axis;
        float halfLength = HarborManager.Instance.Definition.size.x * .5f;
        int acrossCell = Mathf.RoundToInt(middle[across]);

        int bestStep = int.MaxValue;
        for (int sign = 1; sign >= -1; sign -= 2)
        {
            // Cell centres are whole numbers, the first one past the end is half a cell out.
            int first = Mathf.RoundToInt(middle[axis] + sign * (halfLength + .5f));
            for (int step = 0; step <= settings.harborReach && step < bestStep; step++)
            {
                var candidate = Vector2Int.zero;
                candidate[axis] = first + sign * step;
                candidate[across] = acrossCell;
                if (!CanLay(candidate)) continue;

                bestStep = step;
                cell = candidate;
                // Directions: 0 +x, 1 +y, 2 -x, 3 -y. Back towards the pier is against sign.
                towardsPier = sign > 0 ? axis + 2 : axis;
                break;
            }
        }
        return bestStep != int.MaxValue;
    }

    // Both ends of the pier on its middle line, the last plank before the water and the first one off the land.
    // The first piece can sit off that line, so guests walk the planks rather than along the rail.
    private (Vector3 sea, Vector3 land) PierLine(Harbor harbor, Vector2Int root)
    {
        Vector2 middle = FractionalCell(harbor.Center);
        int axis = harbor.Mirrored ? 1 : 0;
        float inset = Mathf.Max(0f, HarborManager.Instance.Definition.size.x * .5f - .5f);
        float sign = root[axis] > middle[axis] ? 1f : -1f;
        Vector2 sea = middle, land = middle;
        sea[axis] = middle[axis] - sign * inset;
        land[axis] = middle[axis] + sign * inset;
        return (CellPointToWorld(sea), CellPointToWorld(land));
    }

    // Fallback for odd harbor art: the open cell nearest its middle.
    private bool TryNearestCell(Harbor harbor, out Vector2Int cell, out int towardsPier)
    {
        Vector3 pier = harbor.Center;
        Vector2Int center = grid.WorldToCell(pier);
        cell = default;
        towardsPier = 0;
        float bestDistance = float.MaxValue;
        int reach = settings.harborReach;
        for (int dy = -reach; dy <= reach; dy++)
        {
            for (int dx = -reach; dx <= reach; dx++)
            {
                var candidate = new Vector2Int(center.x + dx, center.y + dy);
                if (!CanLay(candidate)) continue;
                float distance = (grid.CellToWorld(candidate) - pier).sqrMagnitude;
                if (distance >= bestDistance) continue;
                bestDistance = distance;
                cell = candidate;
            }
        }
        if (bestDistance == float.MaxValue) return false;
        towardsPier = DirectionTowards(cell, pier);
        return true;
    }

    private int DirectionTowards(Vector2Int cell, Vector3 world)
    {
        Vector2 offset = world - grid.CellToWorld(cell);
        int best = 0;
        float bestDot = float.MinValue;
        for (int d = 0; d < PathPlanner.Directions.Length; d++)
        {
            Vector2 step = grid.CellToWorld(cell + PathPlanner.Directions[d]) - grid.CellToWorld(cell);
            float dot = Vector2.Dot(offset, step.normalized);
            if (dot <= bestDot) continue;
            bestDot = dot;
            best = d;
        }
        return best;
    }

    // Cell coordinates of a world point, whole numbers at cell centres.
    private Vector2 FractionalCell(Vector3 world)
    {
        Vector2 origin = grid.CellToWorld(Vector2Int.zero);
        Vector2 ex = (Vector2)grid.CellToWorld(Vector2Int.right) - origin;
        Vector2 ey = (Vector2)grid.CellToWorld(Vector2Int.up) - origin;
        Vector2 p = (Vector2)world - origin;
        float det = ex.x * ey.y - ex.y * ey.x;
        return new Vector2((p.x * ey.y - p.y * ey.x) / det, (ex.x * p.y - ex.y * p.x) / det);
    }

    // World point of fractional cell coordinates, the inverse of FractionalCell.
    private Vector3 CellPointToWorld(Vector2 cell)
    {
        Vector2 origin = grid.CellToWorld(Vector2Int.zero);
        Vector2 ex = (Vector2)grid.CellToWorld(Vector2Int.right) - origin;
        Vector2 ey = (Vector2)grid.CellToWorld(Vector2Int.up) - origin;
        return origin + ex * cell.x + ey * cell.y;
    }

    // Which pieces a harbor reaches, which buildings they lead to, and what is drawn.
    private void Refresh()
    {
        PathPlanner.Reachable(rootOpen.Keys, IsPath, reached);

        buildingEntries.Clear();
        entryOpen.Clear();
        nowBlocked.Clear();
        doorCovered.Clear();
        foreach (PlacedBuilding building in BuildingManager.Instance.Placed)
        {
            if (building == null || building.Definition.IsDecoration) continue;
            BuildingDefinition definition = building.Definition;
            PathPlanner.EntryCells(building.Origin, definition.size, definition.doorSide, definition.doorOffset, entryBuffer);

            bool open = false;
            foreach (Vector2Int entry in entryBuffer)
            {
                if (IsPath(entry) || CanLay(entry)) open = true;
                if (!reached.Contains(entry)) continue;

                buildingEntries[building] = entry;
                // A door gets a stub into it, a path merely passing a doorless building stays straight.
                if (definition.doorSide != DoorSide.None)
                {
                    int outward = PathPlanner.OutwardOf(building.Origin, definition.size, entry);
                    entryOpen.TryGetValue(entry, out int mask);
                    entryOpen[entry] = mask | 1 << PathPlanner.Opposite(outward);
                }
                break;
            }

            if (buildingEntries.ContainsKey(building)) continue;
            nowBlocked.Add(building);
            if (!open) doorCovered.Add(building);
        }

        Version++;
        Draw();
        UpdateBlocked();
    }

    // The way a guest walks between two places along the paths, each a building (from the piece at its door)
    // or a harbor (from its first piece). Fills points from start to end. False when no path joins them,
    // the points are then just the two places, for a straight walk.
    // A walk from or to a harbor also crosses its pier, from or to the boat at its sea end.
    public bool TryGetRoute(Object from, Object to, List<Vector3> points)
    {
        points.Clear();
        bool startOnPath = TryPlaceOf(from, out Vector3 start, out Vector2Int startCell);
        bool endOnPath = TryPlaceOf(to, out Vector3 end, out Vector2Int endCell);
        if (TryPierOf(from, out var pierFrom))
        {
            points.Add(pierFrom.sea);
            points.Add(pierFrom.land);
        }
        points.Add(start);

        bool onPaths = ready && startOnPath && endOnPath && PathPlanner.FindWalk(startCell, endCell, reached.Contains, walkBuffer);
        if (onPaths)
        {
            // Only the corners, straight runs need no points between them.
            for (int i = 1; i < walkBuffer.Count - 1; i++)
            {
                if (walkBuffer[i] - walkBuffer[i - 1] == walkBuffer[i + 1] - walkBuffer[i]) continue;
                points.Add(grid.CellToWorld(walkBuffer[i]));
            }
        }
        points.Add(end);
        if (from != to && TryPierOf(to, out var pierTo))
        {
            points.Add(pierTo.land);
            points.Add(pierTo.sea);
        }
        DropRepeats(points);
        return onPaths;
    }

    // The pier guests walk at this harbor, from where they get on and off the boat to where it meets the land.
    // False when its pier is not walked.
    public bool TryGetPier(Harbor harbor, out Vector3 seaEnd, out Vector3 landEnd)
    {
        bool walked = TryPierOf(harbor, out var pier);
        seaEnd = pier.sea;
        landEnd = pier.land;
        return walked;
    }

    private bool TryPierOf(Object place, out (Vector3 sea, Vector3 land) pier)
    {
        pier = default;
        return place is Harbor harbor && harbor != null && piers.TryGetValue(harbor, out pier);
    }

    // Where a place stands for walking and the piece it is reached from. False when no path reaches it.
    private bool TryPlaceOf(Object place, out Vector3 position, out Vector2Int cell)
    {
        cell = default;
        position = Vector3.zero;
        if (place is Harbor harbor && harbor != null)
        {
            // The pier's land end, where it meets the paths. The pier itself is walked on top, see TryGetRoute.
            if (harborRoots.TryGetValue(harbor, out cell))
            {
                position = grid.CellToWorld(cell);
                return true;
            }
            position = harbor.Center;
            return false;
        }
        if (place is PlacedBuilding building && building != null)
        {
            if (buildingEntries.TryGetValue(building, out cell))
            {
                position = grid.CellToWorld(cell);
                return true;
            }
            position = grid.FootprintCenter(building.Origin, building.Definition.size);
        }
        return false;
    }

    private static void DropRepeats(List<Vector3> points)
    {
        for (int i = points.Count - 1; i > 0; i--)
            if ((points[i] - points[i - 1]).sqrMagnitude < 1e-6f) points.RemoveAt(i);
    }

    // Only cells whose tile changed are touched, the tilemap rebuilds just those chunks.
    private void Draw()
    {
        wanted.Clear();
        foreach (Vector2Int cell in cells) wanted[cell] = MaskWith(cell, null);
        foreach (Vector2Int cell in rootOpen.Keys) wanted[cell] = MaskWith(cell, null);

        cellBuffer.Clear();
        foreach (KeyValuePair<Vector2Int, int> tile in drawn)
            if (!wanted.ContainsKey(tile.Key)) cellBuffer.Add(tile.Key);
        foreach (Vector2Int cell in cellBuffer)
        {
            drawn.Remove(cell);
            pathLayer.SetTile((Vector3Int)cell, null);
        }

        foreach (KeyValuePair<Vector2Int, int> tile in wanted)
        {
            if (drawn.TryGetValue(tile.Key, out int mask) && mask == tile.Value) continue;
            drawn[tile.Key] = tile.Value;
            pathLayer.SetTile((Vector3Int)tile.Key, connectTiles[tile.Value]);
            if (hops.ContainsKey(tile.Key)) ApplyHop(tile.Key);
        }
    }

    // Buildings left without a path. Those that got one back lose the tint. A notice goes out when a reached
    // building gets cut off and, on load, for every one already cut off. A new building without a path gets
    // none, it is offered a route instead.
    private void UpdateBlocked()
    {
        foreach (PlacedBuilding building in blocked)
            if (building != null && !nowBlocked.Contains(building)) Restore(building);

        if (errorNotices != null)
        {
            foreach (PlacedBuilding building in nowBlocked)
            {
                if (blocked.Contains(building) || (!firstRefresh && !connectedBefore.Contains(building))) continue;
                string text = doorCovered.Contains(building) ? doorBlockedText : noRouteText;
                errorNotices.Show(string.Format(text, building.Definition.displayName));
            }
        }
        firstRefresh = false;

        blocked.Clear();
        blocked.UnionWith(nowBlocked);
        connectedBefore.Clear();
        connectedBefore.UnionWith(buildingEntries.Keys);

        // Renderers of demolished buildings or replaced art are dropped.
        spriteBuffer.Clear();
        foreach (SpriteRenderer sprite in originalColors.Keys)
            if (sprite == null) spriteBuffer.Add(sprite);
        foreach (SpriteRenderer sprite in spriteBuffer) originalColors.Remove(sprite);
    }

    // Also run after an upgrade swaps a blocked building's art, which leaves the paths as they are.
    private void TintBlocked()
    {
        foreach (PlacedBuilding building in blocked)
        {
            if (building == null) continue;
            building.GetComponentsInChildren(true, spriteBuffer);
            foreach (SpriteRenderer sprite in spriteBuffer)
            {
                if (originalColors.ContainsKey(sprite)) continue;
                originalColors[sprite] = sprite.color;
                sprite.color = sprite.color * blockedTint;
            }
        }
    }

    private void Restore(PlacedBuilding building)
    {
        building.GetComponentsInChildren(true, spriteBuffer);
        foreach (SpriteRenderer sprite in spriteBuffer)
        {
            if (!originalColors.TryGetValue(sprite, out Color color)) continue;
            sprite.color = color;
            originalColors.Remove(sprite);
        }
    }

    // A copy of the piece's art takes its place and sinks into the smoke, the tile itself goes at once.
    private void PlayRemoval(Vector2Int cell)
    {
        if (removalEffect == null) return;
        var position = (Vector3Int)cell;
        Sprite sprite = pathLayer.GetSprite(position);
        GameObject visual = null;
        if (sprite != null)
        {
            visual = new GameObject("Erased path");
            visual.transform.position = pathLayer.GetCellCenterWorld(position);
            var art = visual.AddComponent<SpriteRenderer>();
            art.sprite = sprite;
            art.color = pathLayer.color * pathLayer.GetColor(position);
            var layer = pathLayer.GetComponent<TilemapRenderer>();
            art.sortingLayerID = layer.sortingLayerID;
            art.sortingOrder = layer.sortingOrder;
        }
        Instantiate(removalEffect).Play(pathLayer.GetCellCenterWorld(position), Vector2Int.one, visual);
    }

    private void Hop(Vector2Int cell, float delay)
    {
        if (settings.layBounce <= 0f || settings.layBounceDuration <= 0f) return;
        hops[cell] = Time.time + delay;
        // Coroutines go on while the component is switched off between refreshes.
        if (hopping == null) hopping = StartCoroutine(Hopping());
    }

    private IEnumerator Hopping()
    {
        while (hops.Count > 0)
        {
            hopBuffer.Clear();
            hopBuffer.AddRange(hops.Keys);
            foreach (Vector2Int cell in hopBuffer) ApplyHop(cell);
            yield return null;
        }
        hopping = null;
    }

    // Waiting pieces stay shrunk, drawn tiles are scaled about their cell's centre.
    private void ApplyHop(Vector2Int cell)
    {
        float t = (Time.time - hops[cell]) / settings.layBounceDuration;
        bool done = t >= 1f;
        if (done) hops.Remove(cell);

        var position = (Vector3Int)cell;
        if (!pathLayer.HasTile(position)) return;
        float scale = done ? 1f : PlaceBounce.Height(t, settings.layBounce);
        pathLayer.SetTileFlags(position, TileFlags.None);
        pathLayer.SetTransformMatrix(position, Matrix4x4.Scale(new Vector3(scale, scale, 1f)));
    }
}
