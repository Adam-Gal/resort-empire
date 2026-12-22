using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Shows what the next level of a building brings and buys it: the building as it is now on the left,
// as it will be on the right, each with its level under it. The title names the building only.
// While that level is being built it shows the time left instead.
public class BuildingUpgradePopup : MonoBehaviour
{
    [SerializeField] private GameObject dialog;
    [SerializeField] private TMP_Text title;

    //The building after the upgrade, with its level under it
    [SerializeField] private Image picture;
    [SerializeField] private TMP_Text nextLevel;

    //Optional, the building as it is now, with its level under it
    [SerializeField] private Image currentPicture;
    [SerializeField] private TMP_Text currentLevel;
    [SerializeField] private TMP_Text capacity;
    [SerializeField] private Button upgradeButton;
    [SerializeField] private TMP_Text upgradePrice;

    //Optional, coin next to the price, hidden while the button counts down
    [SerializeField] private GameObject upgradeCoin;
    [SerializeField] private Button closeButton;

    //Optional, an Image set to Filled that shows how far the upgrade is
    [SerializeField] private Image upgradeProgress;

    [SerializeField] private Button skipButton;
    [SerializeField] private TMP_Text skipPrice;

    //Optional, grows by skipExtraHeight while the skip button shows above the upgrade button,
    //so the dialog is no taller than it needs to be the rest of the time
    [SerializeField] private RectTransform dialogPanel;
    [SerializeField, Min(0f)] private float skipExtraHeight = 108f;

    [Header("Banner")]
    //Picture at the top of the dialog, chosen by the kind of building
    [SerializeField] private Image banner;
    [SerializeField] private CategoryBanner[] banners;
    [SerializeField] private Sprite defaultBanner;

    private Func<bool> tryUpgrade;
    private Action onUpgraded;

    // Price of the upgrade offered, null while one is being built.
    private ResourceCost[] offeredCost;

    // The building whose running upgrade is on screen, the timer follows it.
    private PlacedBuilding upgrading;
    private bool showingUpgrade;
    private float panelHeight;

    private void Awake()
    {
        upgradeButton.onClick.AddListener(OnUpgradeClicked);
        closeButton.onClick.AddListener(Hide);
        if (skipButton != null) skipButton.onClick.AddListener(OnSkipClicked);
        if (dialogPanel != null) panelHeight = dialogPanel.sizeDelta.y;
        dialog.SetActive(false);
    }

    public void Show(PlacedBuilding target, Action upgraded)
    {
        if (target.IsUpgrading)
            ShowUpgrading(target);
        else
            Show(target.Definition, target.Level, () => BuildingUpgrade.Instance.TryUpgrade(target), upgraded);
    }

    // Anything with levels can use it, like a harbor that is not on the build grid.
    public void Show(BuildingDefinition definition, int level, Func<bool> upgrade, Action upgraded)
    {
        StopTimer();
        tryUpgrade = upgrade;
        onUpgraded = upgraded;

        BuildingLevel next = ShowLevels(definition, level);
        upgradePrice.text = $"Vylepšiť · {BuildMenuUI.FormatCost(next.upgradeCost)}";
        if (upgradeCoin != null) upgradeCoin.SetActive(true);
        offeredCost = next.upgradeCost;
        upgradeButton.interactable = ResourceManager.Instance.CanAfford(offeredCost);

        dialog.SetActive(true);
    }

    // The level being built, the upgrade button turns into a countdown.
    public void ShowUpgrading(PlacedBuilding target)
    {
        tryUpgrade = null;
        onUpgraded = null;
        offeredCost = null;

        ShowLevels(target.Definition, target.Level);
        upgradeButton.interactable = false;
        if (upgradeCoin != null) upgradeCoin.SetActive(false);

        upgrading = target;
        showingUpgrade = true;
        if (upgradeProgress != null) upgradeProgress.gameObject.SetActive(true);
        RefreshTimer();

        dialog.SetActive(true);
    }

    public void Hide()
    {
        StopTimer();
        dialog.SetActive(false);
    }

    private void Update()
    {
        if (!dialog.activeSelf) return;

        // Coins can come or go while the dialog is open.
        if (offeredCost != null) upgradeButton.interactable = ResourceManager.Instance.CanAfford(offeredCost);
        if (!showingUpgrade) return;

        // Finished, or the building was demolished while the popup was open.
        if (upgrading == null || !upgrading.IsUpgrading)
        {
            Hide();
            return;
        }
        RefreshTimer();
    }

    private void RefreshTimer()
    {
        upgradePrice.text = $"Vylepšuje sa · {BuildingUpgrade.Format(upgrading.UpgradeRemaining)}";
        if (upgradeProgress != null) upgradeProgress.fillAmount = upgrading.UpgradeProgress;
        RefreshSkip();
    }

    // The price drops as the upgrade goes on, so refresh is needed
    private void RefreshSkip()
    {
        if (skipButton == null) return;

        ResourceCost[] cost = BuildingUpgrade.Instance.GetSkipCost(upgrading);
        ShowSkip(cost != null);
        if (cost == null) return;

        // Short on energy the button stays tappable, a tap explains where energy comes from.
        bool affordable = ResourceManager.Instance.CanAfford(cost);
        if (skipPrice != null)
        {
            skipPrice.text = $"Dokončiť · {BuildMenuUI.FormatCost(cost)}";
            skipPrice.alpha = affordable ? 1f : .5f;
        }
        skipButton.interactable = true;
    }

    private void StopTimer()
    {
        upgrading = null;
        showingUpgrade = false;
        if (upgradeProgress != null) upgradeProgress.gameObject.SetActive(false);
        ShowSkip(false);
    }

    private void ShowSkip(bool show)
    {
        if (skipButton == null) return;
        skipButton.gameObject.SetActive(show);
        if (dialogPanel != null)
            dialogPanel.sizeDelta = new Vector2(dialogPanel.sizeDelta.x, panelHeight + (show ? skipExtraHeight : 0f));
    }

    private void OnSkipClicked()
    {
        PlacedBuilding building = upgrading;
        if (building == null) return;

        // Guard against double taps.
        skipButton.interactable = false;
        if (BuildingUpgrade.Instance.TrySkip(building))
            Hide();
        else
            RefreshSkip();
    }

    // Title, picture and capacity of the level after this one, returns that level.
    private BuildingLevel ShowLevels(BuildingDefinition definition, int level)
    {
        BuildingLevel current = definition.levels[level];
        BuildingLevel next = definition.levels[level + 1];

        title.text = definition.displayName;
        picture.sprite = definition.PictureAt(level + 1);
        if (nextLevel != null) nextLevel.text = $"Úroveň {level + 2}";
        if (currentPicture != null) currentPicture.sprite = definition.PictureAt(level);
        if (currentLevel != null) currentLevel.text = $"Úroveň {level + 1}";
        if (banner != null) banner.sprite = CategoryBanner.Find(banners, definition.category, defaultBanner);

        capacity.gameObject.SetActive(next.capacity > 0);
        // Two lines, it sits under the arrow between the pictures.
        capacity.text = $"Kapacita\n{current.capacity} → {next.capacity}";
        return next;
    }

    private void OnUpgradeClicked()
    {
        // Guard against double taps.
        upgradeButton.interactable = false;
        dialog.SetActive(false);

        if (tryUpgrade != null && tryUpgrade()) onUpgraded?.Invoke();
    }
}