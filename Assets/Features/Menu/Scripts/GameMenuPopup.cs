using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// The game menu, opened by the button in the top right corner of the HUD.
// The game is paused while it is open: the simulation runs on scaled time, the music and UI keep going.
// It sets the music level and leads to two more pages over the same backdrop: about the game,
// and resetting all progress, which asks the player to confirm it first.
public class GameMenuPopup : MonoBehaviour
{
    //Backdrop and dialogs, hidden while the menu is closed
    [SerializeField] private GameObject popupRoot;

    //Button in the HUD that opens the menu
    [SerializeField] private Button openButton;

    //Tapping beside a dialog goes back, from the menu itself it closes it
    [SerializeField] private Button backdropButton;

    [Header("Pages")]
    [SerializeField] private GameObject menuPage;
    [SerializeField] private GameObject aboutPage;
    [SerializeField] private GameObject resetPage;

    [Header("Menu")]
    [SerializeField] private Button closeButton;
    [SerializeField] private Button continueButton;
    [SerializeField] private Button aboutButton;
    [SerializeField] private Button resetButton;
    [SerializeField] private Slider musicSlider;
    [SerializeField] private TMP_Text musicValueText;

    [Header("About")]
    [SerializeField] private Button aboutBackButton;
    [SerializeField] private Button aboutCloseButton;

    [Header("Reset")]
    [SerializeField] private Button resetCancelButton;
    [SerializeField] private Button resetConfirmButton;
    [SerializeField] private Button resetCloseButton;

    [Header("Version")]
    //Small texts under the footers, {0} is replaced with the version of the game
    [SerializeField] private TMP_Text[] versionTexts;
    [SerializeField] private string versionFormat = "verzia {0}";

    private float pausedTimeScale = 1f;

    public bool IsOpen => popupRoot != null && popupRoot.activeSelf;

    private void Awake()
    {
        Listen(openButton, Open);
        Listen(backdropButton, Back);
        Listen(closeButton, Close);
        Listen(continueButton, Close);
        Listen(aboutButton, () => Show(aboutPage));
        Listen(resetButton, () => Show(resetPage));
        Listen(aboutBackButton, () => Show(menuPage));
        Listen(aboutCloseButton, Close);
        Listen(resetCancelButton, () => Show(menuPage));
        Listen(resetCloseButton, () => Show(menuPage));
        Listen(resetConfirmButton, GameReset.ResetProgress);
        if (musicSlider != null) musicSlider.onValueChanged.AddListener(OnMusicChanged);

        string version = string.Format(versionFormat, Application.version);
        foreach (TMP_Text text in versionTexts)
            if (text != null) text.text = version;

        popupRoot.SetActive(false);
    }

    private void OnDestroy()
    {
        // Never leave the next scene paused.
        if (IsOpen) Time.timeScale = pausedTimeScale;
        if (openButton != null) openButton.onClick.RemoveListener(Open);
    }

    private void Update()
    {
        // Android back button, Escape on a keyboard.
        if (IsOpen && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) Back();
    }

    public void Open()
    {
        if (IsOpen) return;

        pausedTimeScale = Time.timeScale;
        Time.timeScale = 0f;

        if (musicSlider != null)
        {
            float level = BackgroundMusic.Instance != null ? BackgroundMusic.Instance.Level : 1f;
            musicSlider.SetValueWithoutNotify(level);
            ShowMusicLevel(level);
        }

        Show(menuPage);
        popupRoot.SetActive(true);
        transform.SetAsLastSibling();
    }

    public void Close()
    {
        if (!IsOpen) return;
        popupRoot.SetActive(false);
        Time.timeScale = pausedTimeScale;
    }

    // From the about or reset page back to the menu, from the menu out of it.
    private void Back()
    {
        if (menuPage != null && !menuPage.activeSelf) Show(menuPage);
        else Close();
    }

    private void Show(GameObject page)
    {
        if (menuPage != null) menuPage.SetActive(page == menuPage);
        if (aboutPage != null) aboutPage.SetActive(page == aboutPage);
        if (resetPage != null) resetPage.SetActive(page == resetPage);
    }

    private void OnMusicChanged(float level)
    {
        if (BackgroundMusic.Instance != null) BackgroundMusic.Instance.Level = level;
        ShowMusicLevel(level);
    }

    private void ShowMusicLevel(float level)
    {
        if (musicValueText != null) musicValueText.text = $"{Mathf.RoundToInt(level * 100f)} %";
    }

    private static void Listen(Button button, UnityEngine.Events.UnityAction action)
    {
        if (button != null) button.onClick.AddListener(action);
    }
}
