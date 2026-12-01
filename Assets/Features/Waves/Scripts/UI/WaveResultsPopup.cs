using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// The wave results, shown once a wave is complete: how satisfied its guests were, as a percentage and stars,
// a perfect stay when every need was served without waiting, how each need fared and what the wave earned.
// The satisfaction is never shown during the wave, this is where the player first sees it.
// Waves ending on several islands at once are shown one after another.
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
    [SerializeField] private Button closeButton;

    [System.Serializable]
    public class NeedCell
    {
        public GameObject root;
        public TMP_Text name;
        public TMP_Text share;
    }

    private readonly Queue<GuestSimulation> pending = new Queue<GuestSimulation>();
    private readonly List<GameObject> cells = new List<GameObject>();
    private bool showing;

    private void Awake()
    {
        if (popupRoot != null) popupRoot.SetActive(false);
        if (needCellTemplate != null && needCellTemplate.root != null) needCellTemplate.root.SetActive(false);
        if (closeButton != null) closeButton.onClick.AddListener(OnCloseClicked);
    }

    private void Start()
    {
        if (GuestManager.Instance != null) GuestManager.Instance.GuestsFinished += OnGuestsFinished;
    }

    private void OnDestroy()
    {
        if (GuestManager.Instance != null) GuestManager.Instance.GuestsFinished -= OnGuestsFinished;
    }

    private void OnGuestsFinished(GuestSimulation guests)
    {
        pending.Enqueue(guests);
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
        GuestSimulation guests = pending.Dequeue();
        Show(guests);
        if (closeButton != null) closeButton.interactable = true;
        if (popupRoot != null) popupRoot.SetActive(true);
        if (guests.IsPerfectStay && confetti != null)
            confetti.Play(perfectBadge != null ? (RectTransform)perfectBadge.transform : null);
    }

    private void Show(GuestSimulation guests)
    {
        GuestWaveData data = guests.Data;
        float score = guests.Satisfaction;

        if (titleText != null) titleText.text = $"Vlna {data.waveNumber} dokončená";
        if (islandText != null)
            islandText.text = IslandProgress.Instance != null ? IslandProgress.Instance.GetIslandName(data.islandId) : data.islandId;
        if (scoreText != null) scoreText.text = $"Spokojnosť hostí {Percent(score)}";

        int earned = guests.Stars;
        for (int i = 0; i < stars.Length; i++)
            if (stars[i] != null) stars[i].color = i < earned ? starLit : starUnlit;

        if (perfectBadge != null) perfectBadge.SetActive(guests.IsPerfectStay);
        FillNeeds(guests.NeedSatisfactions);

        int coins = data.servedRequests * (GuestManager.Instance != null ? GuestManager.Instance.Settings.moneyPerRequest : 0);
        if (reputationText != null) reputationText.text = $"+{guests.Reputation}";
        if (coinsText != null) coinsText.text = $"+{coins.ToString("#,0", Spaces)}";
    }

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

    private const char NoBreak = ' ';

    private static string Percent(float share) => $"{Mathf.RoundToInt(share * 100f)}{NoBreak}%";

    //Thousands apart by a space, like the coin counter
    private static readonly NumberFormatInfo Spaces = new NumberFormatInfo { NumberGroupSeparator = " " };

    private void OnCloseClicked()
    {
        // Guard against double taps.
        if (closeButton != null) closeButton.interactable = false;
        ShowNext();
    }
}
