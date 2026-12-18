using System;
using System.Collections.Generic;
using ResortEmpire.Presentation;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Tilemaps;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;

// The player's path tool. In draw or erase mode one finger drags a route over the cells it passes,
// shown on the preview layer until it is confirmed. Two fingers move and zoom the view as
// always and drop the route being dragged.
// After a building goes up away from the paths, the cheapest route to it is offered the same way.
public class PathTool : MonoBehaviour
{
    public enum Mode { Off, Draw, Erase, Suggest }

    [SerializeField] private PathNetwork paths;
    [SerializeField] private Camera worldCamera;
    [SerializeField] private IslandCameraController cameraController;
    [SerializeField] private BuildPlacementController placement;

    //Drawn over the path layer, holds the route waiting for confirmation
    [SerializeField] private Tilemap previewLayer;
    [SerializeField] private Color drawColor = new Color(.6f, 1f, .7f, .9f);
    [SerializeField] private Color invalidColor = new Color(1f, .35f, .35f, .85f);
    [SerializeField] private Color eraseColor = new Color(1f, .35f, .35f, .9f);
    [SerializeField] private Color suggestColor = new Color(1f, .9f, .5f, .95f);

    //An offered route catches the eye: a glow runs along its new pieces again and again, each piece
    //brightening and swelling a little as it passes. Period is seconds between two glows, spread the delay
    //from one piece to the next
    [SerializeField] private Color suggestGlowColor = new Color(1f, 1f, .85f, 1f);
    [SerializeField, Range(0f, .5f)] private float suggestGlowSwell = .12f;
    [SerializeField, Min(.1f)] private float suggestGlowPeriod = 1.4f;
    [SerializeField, Min(0f)] private float suggestGlowSpread = .06f;

    //Said when a new building is too far from every path for an offer. {0} is the building's name
    [SerializeField] private NoticeStack notices;
    [SerializeField] private string noSuggestionText = "{0}: chodník k nej postav sám";

    // Mode, preview or counts changed, the bar shows them again.
    public event Action Changed;

    public Mode Current { get; private set; }

    // The building a route is offered to, in Suggest mode.
    public PlacedBuilding SuggestedFor { get; private set; }

    // Pieces the preview lays or erases.
    public int Pieces { get; private set; }

    // Cells of the route nothing can be laid on, like under a building.
    public int BlockedPieces { get; private set; }

    public bool CanConfirm => Pieces > 0 && BlockedPieces == 0;

    public bool IsPath(Vector2Int cell) => paths.IsPath(cell);

    private readonly List<Vector2Int> route = new List<Vector2Int>();
    private readonly HashSet<Vector2Int> routeSet = new HashSet<Vector2Int>();
    private readonly List<Vector2Int> touched = new List<Vector2Int>();
    private bool stroking;
    private bool multiTouch;

    private void Start()
    {
        BuildingManager.Instance.Settled += OnSettled;
        previewLayer.ClearAllTiles();
    }

    private void OnDestroy()
    {
        if (BuildingManager.Instance != null) BuildingManager.Instance.Settled -= OnSettled;
    }

    public void Begin(Mode mode)
    {
        ClearRoute();
        if (Current == Mode.Off)
        {
            placement.Cancel();
            placement.Suspended = true;
        }
        Current = mode;
        SuggestedFor = null;
        Changed?.Invoke();
    }

    // A tapped piece: erase mode with that piece picked, a drag picks others instead.
    public void Pick(Vector2Int cell)
    {
        Begin(Mode.Erase);
        if (paths.CanErase(cell)) SetRoute(new[] { cell });
    }

    public void End()
    {
        EndStroke();
        ClearRoute();
        Current = Mode.Off;
        SuggestedFor = null;
        placement.Suspended = false;
        Changed?.Invoke();
    }

    // Lays or erases the previewed route and closes the tool.
    public void Confirm()
    {
        if (!CanConfirm) return;
        if (Current == Mode.Erase) paths.Erase(route);
        else paths.Lay(route);
        End();
    }

    // A building now stands where no path reaches it: the cheapest way there is shown for the player to take or not.
    private void OnSettled(PlacedBuilding building)
    {
        if (Current == Mode.Draw || Current == Mode.Erase) return;
        if (!paths.TrySuggest(building, route, out bool joined))
        {
            if (!joined && !building.Definition.IsDecoration && notices != null)
                notices.Show(string.Format(noSuggestionText, building.Definition.displayName));
            if (Current == Mode.Suggest) End();
            return;
        }

        List<Vector2Int> offered = new List<Vector2Int>(route);
        Begin(Mode.Suggest);
        SuggestedFor = building;
        SetRoute(offered);
    }

    private void Update()
    {
        if (Current == Mode.Suggest) GlowSuggestion();
        if (Current != Mode.Draw && Current != Mode.Erase) return;

        // A second finger hands the view back to the camera and drops the route being dragged.
        if (Touch.activeTouches.Count >= 2)
        {
            if (stroking)
            {
                EndStroke();
                ClearRoute();
                Changed?.Invoke();
            }
            multiTouch = true;
            return;
        }

        Pointer pointer = Pointer.current;
        if (pointer == null) return;
        if (multiTouch)
        {
            if (Touch.activeTouches.Count == 0 && !pointer.press.isPressed) multiTouch = false;
            return;
        }

        if (pointer.press.wasPressedThisFrame)
        {
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;
            stroking = true;
            cameraController.InputLocked = true;
            touched.Clear();
        }

        if (!stroking) return;
        if (pointer.press.isPressed)
        {
            Vector2Int cell = CellUnder(pointer);
            if (touched.Count > 0 && cell == touched[touched.Count - 1]) return;
            PathPlanner.FollowTo(touched, cell);
            SetRoute(touched);
        }
        else
            EndStroke();
    }

    private Vector2Int CellUnder(Pointer pointer)
    {
        Vector3 world = worldCamera.ScreenToWorldPoint(pointer.position.ReadValue());
        return BuildingManager.Instance.Grid.WorldToCell(world);
    }

    private void EndStroke()
    {
        if (stroking) cameraController.InputLocked = false;
        stroking = false;
    }

    private void SetRoute(IEnumerable<Vector2Int> cells)
    {
        route.Clear();
        routeSet.Clear();
        Pieces = 0;
        BlockedPieces = 0;
        foreach (Vector2Int cell in cells)
        {
            if (!routeSet.Add(cell)) continue;
            route.Add(cell);
            if (Current == Mode.Erase)
            {
                if (paths.CanErase(cell)) Pieces++;
            }
            else if (!paths.IsPath(cell))
            {
                if (paths.CanLay(cell)) Pieces++;
                else BlockedPieces++;
            }
        }
        DrawPreview();
        Changed?.Invoke();
    }

    private void ClearRoute()
    {
        route.Clear();
        routeSet.Clear();
        Pieces = 0;
        BlockedPieces = 0;
        previewLayer.ClearAllTiles();
    }

    // New pieces in the tool's colour with the tiles they would get, red where none can go. Paths they join
    // are drawn again with their new tile, so the preview shows how it connects.
    private void DrawPreview()
    {
        previewLayer.ClearAllTiles();
        foreach (Vector2Int cell in route)
        {
            if (Current == Mode.Erase)
            {
                if (paths.CanErase(cell)) SetPreview(cell, paths.MaskWith(cell, null), eraseColor);
                continue;
            }
            if (paths.IsPath(cell))
            {
                SetPreview(cell, paths.MaskWith(cell, routeSet), Color.white);
                continue;
            }
            bool free = paths.CanLay(cell);
            SetPreview(cell, paths.MaskWith(cell, routeSet), !free ? invalidColor : Current == Mode.Suggest ? suggestColor : drawColor);

            if (!free) continue;
            foreach (Vector2Int step in PathPlanner.Directions)
            {
                Vector2Int next = cell + step;
                if (paths.IsPath(next) && !routeSet.Contains(next))
                    SetPreview(next, paths.MaskWith(next, routeSet), Color.white);
            }
        }
    }

    // The glow peaks once a period on each new piece, a little later on each further along the route.
    private void GlowSuggestion()
    {
        int index = 0;
        foreach (Vector2Int cell in route)
        {
            if (paths.IsPath(cell)) continue;
            float phase = (Time.time - index++ * suggestGlowSpread) / suggestGlowPeriod;
            float glow = Mathf.Pow(.5f + .5f * Mathf.Cos(phase * 2f * Mathf.PI), 4f);

            var position = (Vector3Int)cell;
            previewLayer.SetColor(position, Color.Lerp(suggestColor, suggestGlowColor, glow));
            float scale = 1f + suggestGlowSwell * glow;
            previewLayer.SetTransformMatrix(position, Matrix4x4.Scale(new Vector3(scale, scale, 1f)));
        }
    }

    private void SetPreview(Vector2Int cell, int mask, Color color)
    {
        var position = (Vector3Int)cell;
        previewLayer.SetTile(position, paths.TileFor(mask));
        previewLayer.SetTileFlags(position, TileFlags.None);
        previewLayer.SetColor(position, color);
    }
}
