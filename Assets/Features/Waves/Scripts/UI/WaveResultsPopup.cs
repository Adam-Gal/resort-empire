using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;

// The wave results, shown once a wave is complete: how satisfied its guests were, as a percentage and stars,
// a perfect stay when every need was served without waiting, how each need fared and what the wave earned.
// The satisfaction is never shown during the wave, this is where the player first sees it.
// The resources zone shows what every guest paid as a regular guest. After a wave with VIPs the panel grows down
// and a second zone under it shows the coins the VIPs paid on top, as their tips.
// Nothing is paid until the player claims the reward here. Rewards of several waves, or ones left unclaimed
// when the game was closed, are shown one after another.
public class WaveResultsPopup : MonoBehaviour
{
    //Backdrop and dialog, hidden while no results are shown
    [SerializeField] private GameObject popupRoot;

    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text islandText;
    [SerializeField] private TMP_Text scoreText;

    //Table of how each need fared: one cell per need, its name on the left and its share on the right.
    //The template cell stays hidden, a copy is made for every need
    [SerializeField] private RectTransform needsTable;
    [SerializeField] private NeedCell needCellTemplate;

    //Left to right, as many lit as the wave earned
    [SerializeField] private Image[] stars;
    [SerializeField] private Color starLit = new Color(1f, .72f, .11f);
    [SerializeField] private Color starUnlit = new Color(.18f, .35f, .38f, .25f);

    //Shown for a perfect stay only, celebrated with confetti bursting from it
    [SerializeField] private GameObject perfectBadge;
    [SerializeField] private UIConfetti confetti;

    [SerializeField] private TMP_Text reputationText;
    [SerializeField] private TMP_Text coinsText;

    //Energy the wave earned, the whole row hides when it earned none
    [SerializeField] private GameObject energyRow;
    [SerializeField] private TMP_Text energyText;

    //Shown when the guaranteed minimum paid more than the wave earned
   // [SerializeField] private GameObject guaranteedNote;

    [Header("VIP tips")]
    //Shown only after a wave with VIPs: the title of the tips and the zone under it with the VIPs' extra coins
    [SerializeField] private GameObject vipTipsTitle;
    [SerializeField] private GameObject vipResourcesZone;
    [SerializeField] private TMP_Text vipCoinsText;

    //Energy card in the VIP zone, shown only when the VIPs tipped energy
    [SerializeField] private GameObject vipEnergyCard;
    [SerializeField] private TMP_Text vipEnergyText;

    //Grows by vipExtraHeight to make room for the tips and stays centered on screen.
    //Whatever is anchored to its bottom, like the claim button, moves down with that edge
    [SerializeField] private RectTransform dialogPanel;
    [SerializeField, Min(0f)] private float vipExtraHeight = 230f;

    //Pays the reward and shows the next one
    [FormerlySerializedAs("closeButton")]
    [SerializeField] private Button claimButton;
    [SerializeField] private TMP_Text claimLabel;

    //Seconds the next results are on screen before their reward can be claimed, so a double tap
    //on the last ones does not claim them unseen
    [SerializeField, Min(0f)] private float nextClaimDelay = .5f;

    [System.Serializable]
    public class NeedCell
    {
        public GameObject root;
        public TMP_Text name;
        public TMP_Text share;
    }

    private readonly Queue<WaveReward> pending = new Queue<WaveReward>();
    private readonly List<GameObject> cells = new List<GameObject>();
    private WaveReward shown;
    private bool showing;
    private float claimableAt;

    // The panel as laid out in the prefab, without the tips.
    private Vector2 panelSize;
    private Vector2 panelPosition;

    private void Awake()
    {
        if (popupRoot != null) popupRoot.SetActive(false);
        if (needCellTemplate != null && needCellTemplate.root != null) needCellTemplate.root.SetActive(false);
        if (claimButton != null) claimButton.onClick.AddListener(OnClaimClicked);
        if (claimLabel != null) claimLabel.text = "Prevziať";
        if (dialogPanel != null)
        {
            panelSize = dialogPanel.sizeDelta;
            panelPosition = dialogPanel.anchoredPosition;
        }
    }

    private void Start()
    {
        RewardManager rewards = RewardManager.Instance;
        if (rewards == null) return;

        rewards.RewardAdded += OnRewardAdded;

        // Rewards left unclaimed when the game was closed come back first.
        foreach (WaveReward reward in rewards.Pending) pending.Enqueue(reward);
        if (!showing) ShowNext();
    }

    private void OnDestroy()
    {
        if (RewardManager.Instance != null) RewardManager.Instance.RewardAdded -= OnRewardAdded;
    }

    private void OnRewardAdded(WaveReward reward)
    {
        pending.Enqueue(reward);
        if (!showing) ShowNext();
    }

    private void ShowNext()
    {
        if (pending.Count == 0)
        {
            showing = false;
            if (confetti != null) confetti.Clear();
            if (popupRoot != null) popupRoot.SetActive(false);
            return;
        }

        showing = true;
        if (confetti != null) confetti.Clear();
        shown = pending.Dequeue();
        Show(shown);
        if (claimButton != null) claimButton.interactable = true;
        if (popupRoot != null) popupRoot.SetActive(true);
        if (shown.perfectStay && confetti != null)
            confetti.Play(perfectBadge != null ? (RectTransform)perfectBadge.transform : null);
    }

    private void Show(WaveReward reward)
    {
        if (titleText != null) titleText.text = $"Vlna {reward.waveNumber} dokončená";
        if (islandText != null)
            islandText.text = IslandProgress.Instance != null ? IslandProgress.Instance.GetIslandName(reward.islandId) : reward.islandId;
        if (scoreText != null) scoreText.text = $"Spokojnosť hostí {Percent(reward.satisfaction)}";

        for (int i = 0; i < stars.Length; i++)
            if (stars[i] != null) stars[i].color = i < reward.stars ? starLit : starUnlit;

        if (perfectBadge != null) perfectBadge.SetActive(reward.perfectStay);
        FillNeeds(reward.needs);

        if (reputationText != null) reputationText.text = Gain(reward.reputation);
        // Regular pay of all guests, VIPs included; what the VIPs paid on top shows as tips below.
        if (coinsText != null) coinsText.text = Gain(reward.coins - reward.vipTipCoins);
     //   if (guaranteedNote != null) guaranteedNote.SetActive(reward.guaranteed);
        // Energy for the wave itself sits with the regular pay, the VIPs' energy tip in their own zone.
        if (energyRow != null) energyRow.SetActive(reward.energy > 0);
        if (energyText != null) energyText.text = Gain(reward.energy);
        ShowVipTips(reward.vipGuests > 0, reward.vipTipCoins, reward.vipTipEnergy);
    }

    // The tips title and zone after a wave with VIPs, the panel grown down to hold them. Back to the prefab's layout otherwise.
    private void ShowVipTips(bool show, long tips, int energy)
    {
        if (vipTipsTitle != null) vipTipsTitle.SetActive(show);
        if (vipResourcesZone != null) vipResourcesZone.SetActive(show);
        if (vipCoinsText != null) vipCoinsText.text = Gain(tips);
        if (vipEnergyCard != null) vipEnergyCard.SetActive(show && energy > 0);
        if (vipEnergyText != null) vipEnergyText.text = Gain(energy);
        if (dialogPanel == null) return;

        float extra = show ? vipExtraHeight : 0f;
        dialogPanel.sizeDelta = panelSize + new Vector2(0f, extra);
        // Grows evenly up and down around its centered pivot, so the dialog stays in the middle of the screen.
        dialogPanel.anchoredPosition = panelPosition - new Vector2(0f, extra * (.5f - dialogPanel.pivot.y));
    }

    // A gain on a resource card, thousands apart like the counters: "+1 250".
    private static string Gain(long amount) => $"+{amount.ToString("#,0", Spaces)}";

    // One cell per need its guests asked for, basic ones first.
    private void FillNeeds(IReadOnlyList<NeedSatisfaction> needs)
    {
        foreach (GameObject cell in cells) Destroy(cell);
        cells.Clear();
        if (needsTable == null || needCellTemplate == null || needCellTemplate.root == null) return;

        foreach (BuildingCategory category in Order)
        {
            foreach (NeedSatisfaction need in needs)
            {
                if (need.category != category || need.units <= 0) continue;

                GameObject cell = Instantiate(needCellTemplate.root, needsTable);
                cell.SetActive(true);
                // The copy keeps the template's children, found again by the template's names.
                cell.transform.Find(needCellTemplate.name.name).GetComponent<TMP_Text>().text = GuestNeedsInfo.ServiceName(category);
                cell.transform.Find(needCellTemplate.share.name).GetComponent<TMP_Text>().text = Percent(need.Average);
                cells.Add(cell);
            }
        }
    }

    private static readonly BuildingCategory[] Order =
    {
        BuildingCategory.Rooms, BuildingCategory.Food, BuildingCategory.Drinks,
        BuildingCategory.Pool, BuildingCategory.Spa, BuildingCategory.Tennis, BuildingCategory.Activities
    };

    private const char NoBreak = '\u00A0';

    private static string Percent(float share) => $"{Mathf.RoundToInt(share * 100f)}{NoBreak}%";

    //Thousands apart by a space, like the coin counter
    private static readonly NumberFormatInfo Spaces = new NumberFormatInfo { NumberGroupSeparator = "\u00A0" };

    private void OnClaimClicked()
    {
        if (Time.unscaledTime < claimableAt) return;

        // Guard against double taps, the manager also pays a reward only once.
        if (claimButton != null) claimButton.interactable = false;
        if (RewardManager.Instance != null) RewardManager.Instance.Claim(shown);
        shown = null;
        claimableAt = Time.unscaledTime + nextClaimDelay;
        ShowNext();
    }
}