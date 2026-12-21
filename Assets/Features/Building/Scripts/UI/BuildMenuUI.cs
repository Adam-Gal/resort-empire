using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Small round actions for the selected cell, and a side panel shop with categories.
public class BuildMenuUI : MonoBehaviour
{
    [SerializeField] private BuildPlacementController placement;
    [SerializeField] private Button openButton;

    //Hint on the build button after tapping a free cell
    [SerializeField] private float openPulseScale = 1.25f;
    [SerializeField] private float openPulseDuration = .35f;

    [Header("Selection")]
    [SerializeField] private GameObject selectionBar;
    [SerializeField] private TMP_Text selectionTitle;
    [SerializeField] private BuildActionButton actionTemplate;
    [SerializeField] private Sprite buildIcon;
    [SerializeField] private Sprite upgradeIcon;
    [SerializeField] private Sprite moveIcon;
    [SerializeField] private Sprite demolishIcon;
    [SerializeField] private Sprite clearIcon;
    [SerializeField] private Sprite hireIcon;
    [SerializeField] private Color primaryColor = new Color32(0x27, 0x8E, 0x89, 0xFF);
    [SerializeField] private Color secondaryColor = new Color32(0x16, 0x3E, 0x46, 0xFF);
    [SerializeField] private Color destructiveColor = new Color32(0xCD, 0x3A, 0x3A, 0xFF);

    [Header("Shop")]
    [SerializeField] private GameObject shopPanel;
    [SerializeField] private Button closeShopButton;
    [SerializeField] private BuildShopCard cardTemplate;
    [SerializeField] private Button[] tabButtons;
    [SerializeField] private Color activeTabColor = new Color32(0x27, 0x8E, 0x89, 0xFF);
    [SerializeField] private Color idleTabColor = new Color32(0xFF, 0xF5, 0xE3, 0xFF);
    [SerializeField] private Color activeTabText = new Color32(0xFF, 0xF5, 0xE3, 0xFF);
    [SerializeField] private Color idleTabText = new Color32(0x16, 0x3E, 0x46, 0xFF);

    [Header("Placement")]
    [SerializeField] private GameObject placementBar;
    [SerializeField] private TMP_Text placementHint;

    //Bottom right corner, where the build button is: the confirm button with cancel right of it, like the path tool
    [SerializeField] private RectTransform placementCorner;
    [SerializeField] private Sprite confirmIcon;
    [SerializeField] private Sprite cancelIcon;
    [SerializeField] private Color buildColor = new Color32(0x3F, 0x9C, 0x4E, 0xFF);

    [Header("Demolish dialog")]
    [SerializeField] private GameObject demolishDialog;
    [SerializeField] private TMP_Text demolishTitle;
    [SerializeField] private TMP_Text demolishRefund;
    [SerializeField] private Button demolishConfirm;
    [SerializeField] private Button[] demolishCancel;

    [Header("Upgrade")]
    [SerializeField] private BuildingUpgradePopup upgradePopup;

    //Buildings are only upgraded between waves
    [SerializeField] private WaveHud waveHud;

    [Header("Workers")]
    [SerializeField] private BuildingEmployeesPopup workersPopup;

    [Header("Paths")]
    [SerializeField] private PathToolUI pathTool;

    private readonly List<BuildActionButton> actions = new List<BuildActionButton>();
    private BuildActionButton placementConfirm;
    private BuildActionButton placementCancel;
    private readonly List<BuildShopCard> cards = new List<BuildShopCard>();
    private int usedActions;
    private Vector3? placeAt;
    private BuildingCategory? shopFilter;
    private Coroutine openPulse;

    // The building the selection bar is showing, refreshed when its upgrade finishes.
    private PlacedBuilding selectedBuilding;
    private bool wasWave;

    private void Start()
    {
        openButton.onClick.AddListener(() => OpenShop(placeAt));
        closeShopButton.onClick.AddListener(CloseAll);
        placementConfirm = Instantiate(actionTemplate, placementCorner);
        placementCancel = Instantiate(actionTemplate, placementCorner);

        // First tab is everything, the rest follow BuildingCategory.
        for (int i = 0; i < tabButtons.Length; i++)
        {
            BuildingCategory? filter = i == 0 ? (BuildingCategory?)null : (BuildingCategory)(i - 1);
            tabButtons[i].onClick.AddListener(() => ShowShopTab(filter));
        }

        placement.CanConfirmChanged += value => placementConfirm.SetInteractable(value);
        placement.Tapped += ShowSelection;
        BuildingUpgrade.Instance.UpgradeFinished += OnUpgradeFinished;
        ResourceManager.Instance.ResourceChanged += OnResourceChanged;

        foreach (Button cancel in demolishCancel)
            cancel.onClick.AddListener(() => demolishDialog.SetActive(false));
        demolishDialog.SetActive(false);

        actionTemplate.gameObject.SetActive(false);
        cardTemplate.gameObject.SetActive(false);
        CloseAll();
        placementBar.SetActive(false);
    }

    private void OnDestroy()
    {
        if (BuildingUpgrade.Instance != null) BuildingUpgrade.Instance.UpgradeFinished -= OnUpgradeFinished;
        if (ResourceManager.Instance != null) ResourceManager.Instance.ResourceChanged -= OnResourceChanged;
    }

    // The bars and the shop sit at the bottom of the screen, where the wave service cards are.
    private void LateUpdate()
    {
        // Nothing new is built on an island while its wave runs.
        bool wave = waveHud.IsWaveActive;
        bool paths = pathTool != null && pathTool.IsOpen;
        openButton.gameObject.SetActive(!wave && !paths && !placementBar.activeSelf);
        // The selected building's buttons were made before the wave, moving and upgrading are not offered during it.
        if (wave && (shopPanel.activeSelf || !wasWave && selectionBar.activeSelf)) CloseAll();
        wasWave = wave;

        waveHud.SetPlacing(placementBar.activeSelf);
        waveHud.SetCovered(selectionBar.activeSelf || placementBar.activeSelf || shopPanel.activeSelf || paths);
    }

    // A building is being placed or the shop is open, other tools wait.
    public bool IsBusy => placementBar.activeSelf || shopPanel.activeSelf;

    public void ShowSelection(Vector2Int cell, UnityEngine.Object occupant, Vector3 world)
    {
        selectedBuilding = null;
        upgradePopup.Hide();
        workersPopup.Hide();
        BuildingManager manager = BuildingManager.Instance;
        IslandProgress islands = IslandProgress.Instance;
        shopPanel.SetActive(false);
        placeAt = null;
        BeginActions();

        IslandProgress.Bridge bridge = islands != null ? islands.PickBridge(world) : null;
        IslandProgress.Island locked = islands != null ? islands.GetLockedIsland(world) : null;
        Harbor harbor = HarborManager.Instance != null ? HarborManager.Instance.Pick(world) : null;
        if (bridge != null)
            ShowBridge(bridge);
        else if (harbor != null)
            ShowHarbor(harbor);
        else if (locked != null)
        {
            placement.ClearSelection();
            islands.OnLockedIslandTapped(locked);
        }
        else if (occupant is PlacedBuilding building)
            ShowBuilding(building);
        else if (occupant is RuinedBuilding ruin)
            ShowRuin(ruin);
        else if (pathTool != null && pathTool.TryOpenAt(cell))
            placement.ClearSelection();
        else if (manager.GetClearCost(cell) != null)
            ShowObstacle(cell);
        else
            ShowGround(cell, world);

        selectionBar.SetActive(usedActions > 0);
    }

    private void ShowBuilding(PlacedBuilding building)
    {
        BuildingManager manager = BuildingManager.Instance;
        selectionTitle.text = building.Definition.HasLevel(building.Level)
            ? $"{building.Definition.displayName} · Level {building.Level + 1}"
            : building.Definition.displayName;
        placement.ShowSelection(building.Origin, building.Definition.size, building.transform.GetChild(0));
        selectedBuilding = building;

        // The next level is being built: a grey button, and the popup with the time left opens by itself.
        if (building.IsUpgrading)
        {
            AddGreyedAction("Vylepšuje sa", upgradeIcon);
            upgradePopup.ShowUpgrading(building);
        }
        else if (BuildingUpgrade.Instance.CanUpgrade(building) && !waveHud.IsWaveActive)
            AddAction("Vylepšiť", upgradeIcon, primaryColor, true, () => upgradePopup.Show(building, () => OnUpgradeBought(building)));

        // Nothing below during a wave: guests are inside or on their way, and its speed up and path belong to this spot.
        if (HasWave(building)) return;

        if (building.Definition.isEmploying)
            AddAction("Najať", hireIcon, secondaryColor, true, () =>
            {
                upgradePopup.Hide();
                workersPopup.Show(building);
            });

        AddAction("Presunúť", moveIcon, secondaryColor, true, () =>
        {
            CloseAll();
            BeginPlacing(building.Definition, null, "Presunúť");
            placement.BeginMove(building);
        });
        if (!building.Definition.canRemove) return;

        if (building.Definition.IsDecoration)
        {
            // Cleared like jungle, nothing is paid back.
            AddAction("Cost: 0", clearIcon, primaryColor, true, () =>
            {
                manager.Remove(building);
                CloseAll();
            }, true);
            return;
        }

        AddAction("Zbúrať", demolishIcon, destructiveColor, true, () => OpenDemolishDialog(building));
    }

    // Asks the building's own island, the view can be on another one.
    private static bool HasWave(PlacedBuilding building) => HasWave(building.Origin, building.Definition.size);

    private static bool HasWave(Vector2Int origin, Vector2Int size) =>
        WaveManager.Instance != null && WaveManager.Instance.IsWaveAt(
            BuildingManager.Instance.Grid.FootprintCenter(origin, size));

    private void OnUpgradeBought(PlacedBuilding building)
    {
            ShowUpgraded(building);
       //     upgradePopup.Hide();
    }

    // Shows the building again with its current buttons.
    private void ShowUpgraded(PlacedBuilding building)
    {
        BeginActions();
        ShowBuilding(building);
        selectionBar.SetActive(usedActions > 0);
    }

    // Selecting the new art again pops it, which is the upgrade animation.
    private void OnUpgradeFinished(PlacedBuilding building)
    {
        if (building == selectedBuilding && selectionBar.activeSelf) ShowUpgraded(building);
    }

    private void OpenDemolishDialog(PlacedBuilding building)
    {
        string refund = FormatCost(BuildingManager.Instance.GetRefund(building), false);
        demolishTitle.text = $"Zbúrať {building.Definition.displayName}?";
        demolishRefund.text = $"Získaš späť: {refund}";
        demolishConfirm.onClick.RemoveAllListeners();
        demolishConfirm.onClick.AddListener(() =>
        {
            demolishDialog.SetActive(false);
            if (!HasWave(building)) BuildingManager.Instance.Demolish(building);
            CloseAll();
        });
        demolishDialog.SetActive(true);
    }

    private void ShowRuin(RuinedBuilding ruin)
    {
        selectionTitle.text = ruin.RestoredBuilding.displayName + " · zničený";
        placement.ShowSelection(ruin.Origin, ruin.RestoredBuilding.size, ruin.transform);
        if (HasWave(ruin.Origin, ruin.RestoredBuilding.size)) return;

        bool canAfford = ResourceManager.Instance.CanAfford(ruin.RestoreCost);
        AddAction("Obnoviť " + FormatCost(ruin.RestoreCost), buildIcon, primaryColor, canAfford, () =>
        {
            BuildingManager.Instance.TryRestore(ruin);
            CloseAll();
        }, true);
    }

    private void ShowBridge(IslandProgress.Bridge bridge)
    {
        IslandProgress islands = IslandProgress.Instance;
        placement.ClearSelection();

        // The island the bridge stands on has to be open first.
        string problem = islands.GetBridgeProblem(bridge);
        if (problem != null)
        {
            islands.ShowBridgeProblem(bridge);
            return;
        }

        // Not during a wave on the island it is repaired from.
        if (WaveManager.Instance != null && WaveManager.Instance.IsWaveRunning(bridge.fromIsland)) return;

        selectionTitle.text = bridge.displayName + " · zničený";
        // Stays tappable without the coins, so the player learns what is missing.
        AddAction("Opraviť " + FormatCost(bridge.repairCost), buildIcon, primaryColor, true, () =>
        {
            if (!islands.CanAffordRepair(bridge)) islands.ShowMissingForRepair(bridge);
            else islands.TryRepair(bridge);
            CloseAll();
        }, true);
    }

    // Harbors are off the grid, they can only be upgraded.
    private void ShowHarbor(Harbor harbor)
    {
        HarborManager harbors = HarborManager.Instance;
        ShowHarborSelection(harbor, harbors.Definition.size);
        selectionTitle.text = $"{harbors.Definition.displayName} · Level {harbor.Level + 1}";

        if (harbors.CanUpgrade(harbor) && !waveHud.IsWaveActive)
            AddAction("Vylepšiť", upgradeIcon, primaryColor, true, () =>
                upgradePopup.Show(harbors.Definition, harbor.Level, () => harbors.TryUpgrade(harbor), () =>
                {
                    BeginActions();
                    ShowHarbor(harbor);
                    selectionBar.SetActive(usedActions > 0);
                }));
        else if (!harbors.CanUpgrade(harbor))
            AddAction("Max. level", upgradeIcon, secondaryColor, false, () => { });
    }

    // Outline and pop like a building, on the cells nearest to the harbor's middle.
    private void ShowHarborSelection(Harbor harbor, Vector2Int size)
    {
        BuildGrid grid = BuildingManager.Instance.Grid;
        if (harbor.Mirrored) size = new Vector2Int(size.y, size.x);

        Vector2Int guess = grid.WorldToCell(harbor.Center) - size / 2;
        Vector2Int best = guess;
        float bestDistance = float.MaxValue;
        for (int x = -2; x <= 2; x++)
        {
            for (int y = -2; y <= 2; y++)
            {
                Vector2Int origin = guess + new Vector2Int(x, y);
                float distance = Vector2.Distance(grid.FootprintCenter(origin, size), harbor.Center);
                if (distance >= bestDistance) continue;
                best = origin;
                bestDistance = distance;
            }
        }
        placement.ShowSelection(best, size, harbor.Art);
    }

    private void ShowObstacle(Vector2Int cell)
    {
        BuildingManager manager = BuildingManager.Instance;
        manager.Grid.TryGetObstacle(cell, out Vector2Int origin);
        Vector2Int size = manager.Grid.GetObstacleSize(origin);
        ResourceCost[] cost = manager.GetClearCost(cell);

        selectionTitle.text = manager.Grid.GetCategory(cell).displayName;
        placement.ShowSelection(origin, size, null, true);
        if (HasWave(origin, size)) return;

        AddAction("Cost: " + FormatCost(cost), clearIcon, primaryColor, ResourceManager.Instance.CanAfford(cost), () =>
        {
            manager.TryClear(cell);
            CloseAll();
        }, true);
    }

    private void ShowGround(Vector2Int cell, Vector3 world)
    {
        BuildingManager manager = BuildingManager.Instance;
        TileCategory category = manager.Grid.GetCategory(cell);
        placement.ShowSelection(cell, Vector2Int.one);
        if (manager.Grid.IsBlocked(cell) || waveHud.IsWaveActive) return;

        foreach (BuildingDefinition definition in manager.Buildings)
        {
            if (!definition.showInShop || !definition.CanStandOn(category)) continue;

            placeAt = world;
            PulseOpenButton();
            return;
        }
    }

    private void PulseOpenButton()
    {
        if (openPulse != null) StopCoroutine(openPulse);
        openPulse = StartCoroutine(PulseOpenButtonRoutine());
    }

    private IEnumerator PulseOpenButtonRoutine()
    {
        Transform button = openButton.transform;
        for (float time = 0f; time < openPulseDuration; time += Time.unscaledDeltaTime)
        {
            float wave = Mathf.Sin(time / openPulseDuration * Mathf.PI);
            button.localScale = Vector3.one * (1f + (openPulseScale - 1f) * wave);
            yield return null;
        }
        button.localScale = Vector3.one;
        openPulse = null;
    }

    private void OpenShop(Vector3? world)
    {
        placeAt = world;
        selectionBar.SetActive(false);
        placement.ClearSelection();
        shopPanel.SetActive(true);
        ShowShopTab(shopFilter);
    }

    // The open shop says again what the player can afford.
    private void OnResourceChanged(ResourceType type, long amount, long delta)
    {
        if (type == ResourceType.Money && shopPanel.activeSelf) ShowShopTab(shopFilter);
    }

    private void ShowShopTab(BuildingCategory? filter)
    {
        shopFilter = filter;
        for (int i = 0; i < tabButtons.Length; i++)
        {
            bool active = i == 0 ? filter == null : filter == (BuildingCategory)(i - 1);
            tabButtons[i].image.color = active ? activeTabColor : idleTabColor;
            tabButtons[i].GetComponentInChildren<TMP_Text>().color = active ? activeTabText : idleTabText;
        }

        foreach (BuildShopCard card in cards) card.gameObject.SetActive(false);

        int used = 0;
        foreach (BuildingDefinition definition in BuildingManager.Instance.Buildings)
        {
            if (!definition.showInShop || (filter != null && definition.ShopCategory != filter)) continue;

            if (used == cards.Count)
                cards.Add(Instantiate(cardTemplate, cardTemplate.transform.parent));
            cards[used++].Show(definition, FormatCost(definition.cost), GetProblem(definition), () => OnCardPicked(definition));
        }
    }

    private string GetProblem(BuildingDefinition definition)
    {
        if (!ResourceManager.Instance.CanAfford(definition.cost)) return "Málo mincí";
        if (!placeAt.HasValue) return null;

        BuildGrid grid = BuildingManager.Instance.Grid;
        Vector2Int origin = BuildPlacementController.OriginAround(definition, grid.WorldToCell(placeAt.Value));
        return grid.CanPlace(definition, origin) ? null : "Nezmestí sa";
    }

    private void OnCardPicked(BuildingDefinition definition)
    {
        Vector3? world = placeAt;
        CloseAll();
        BeginPlacing(definition, FormatCost(definition.cost), "Postaviť");
        placement.BeginPlace(definition, world);
    }

    private void BeginPlacing(BuildingDefinition definition, string price, string confirmText)
    {
        placementHint.text = price != null ? $"Ťahaj budovu · {price}" : "Ťahaj budovu";
        placementConfirm.Show(confirmText, confirmIcon, buildColor, true, OnConfirm);
        placementCancel.Show("Zrušiť", cancelIcon, secondaryColor, true, EndPlacement);
        placementBar.SetActive(true);
    }

    private void BeginActions()
    {
        usedActions = 0;
        foreach (BuildActionButton action in actions) action.gameObject.SetActive(false);
    }

    private void AddAction(string text, Sprite icon, Color color, bool interactable, Action onClick, bool showCoin = false)
    {
        NextAction().Show(text, icon, color, interactable, onClick, showCoin);
    }

    private void AddGreyedAction(string text, Sprite icon)
    {
        NextAction().ShowGreyed(text, icon);
    }

    private BuildActionButton NextAction()
    {
        if (usedActions == actions.Count)
            actions.Add(Instantiate(actionTemplate, actionTemplate.transform.parent));
        return actions[usedActions++];
    }

    public void CloseAll()
    {
        placeAt = null;
        selectedBuilding = null;
        workersPopup.Hide();
        selectionBar.SetActive(false);
        shopPanel.SetActive(false);
        placement.ClearSelection();
    }

    private void OnConfirm()
    {
        placement.Confirm();
        placementBar.SetActive(placement.IsPlacing);
    }

    private void EndPlacement()
    {
        placement.Cancel();
        placementBar.SetActive(false);
    }

    //Thousands apart by a space, like on the wave results
    private static readonly NumberFormatInfo Spaces = new NumberFormatInfo { NumberGroupSeparator = "\u00A0" };

    // abbreviate keeps short labels short, full numbers read better in sentences.
    // A price is only shortened when that hides nothing: 1500 is 1.5K, but 1550 stays 1 550.
    public static string FormatCost(ResourceCost[] costs, bool abbreviate = true)
    {
        var text = new StringBuilder();
        foreach (ResourceCost cost in costs)
        {
            if (text.Length > 0) text.Append(", ");
            text.Append(abbreviate && ResourceCounterUI.IsExact(cost.amount)
                ? ResourceCounterUI.Abbreviate(cost.amount)
                : cost.amount.ToString("#,0", Spaces));
        }
        return text.ToString();
    }
}