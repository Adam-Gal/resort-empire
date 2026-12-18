using TMPro;
using UnityEngine;
using UnityEngine.UI;

// The path tool's round button over the build button, and its bar along the bottom: the Kresliť | Gumovať switch
// at the very bottom with the title over it, and in the bottom right corner where the build button is, the cancel
// button with the confirm button left of it once there is something to lay or erase, so the map stays in view.
public class PathToolUI : MonoBehaviour
{
    [SerializeField] private PathTool tool;
    [SerializeField] private BuildMenuUI buildMenu;

    //Paths are not changed while a wave runs, like buildings
    [SerializeField] private WaveHud waveHud;
    [SerializeField] private Button openButton;

    [Header("Bar")]
    [SerializeField] private GameObject bar;
    [SerializeField] private TMP_Text title;
    [SerializeField] private BuildActionButton actionTemplate;

    //Bottom right corner of the bar, holds the confirm and cancel buttons
    [SerializeField] private RectTransform cornerSlot;
    [SerializeField] private Sprite confirmIcon;
    [SerializeField] private Sprite eraseIcon;
    [SerializeField] private Sprite closeIcon;

    //Building and drawing
    [SerializeField] private Color buildColor = new Color32(0x3F, 0x9C, 0x4E, 0xFF);
    [SerializeField] private Color secondaryColor = new Color32(0x16, 0x3E, 0x46, 0xFF);
    [SerializeField] private Color destructiveColor = new Color32(0xCD, 0x3A, 0x3A, 0xFF);

    [Header("Mode switch")]
    //Pill with the two modes, hidden while a route is offered
    [SerializeField] private GameObject modeSwitch;
    [SerializeField] private Button drawTab;
    [SerializeField] private Button eraseTab;

    //The half not in use: no fill, dark text and icon, like an idle shop tab
    [SerializeField] private Color idleTabFill = new Color(1f, 1f, 1f, 0f);
    [SerializeField] private Color idleTabText = new Color32(0x16, 0x3E, 0x46, 0xFF);
    [SerializeField] private Color activeTabText = new Color32(0xFF, 0xF5, 0xE3, 0xFF);

    private BuildActionButton confirm;
    private BuildActionButton close;

    public bool IsOpen => bar.activeSelf;

    private void Start()
    {
        openButton.onClick.AddListener(Open);
        drawTab.onClick.AddListener(() => Switch(PathTool.Mode.Draw));
        eraseTab.onClick.AddListener(() => Switch(PathTool.Mode.Erase));
        tool.Changed += Show;

        actionTemplate.gameObject.SetActive(false);
        confirm = Instantiate(actionTemplate, cornerSlot);
        close = Instantiate(actionTemplate, cornerSlot);
        bar.SetActive(false);
    }

    private void OnDestroy()
    {
        if (tool != null) tool.Changed -= Show;
    }

    private void LateUpdate()
    {
        bool wave = waveHud.IsWaveActive;
        if (wave && tool.Current != PathTool.Mode.Off) tool.End();
        openButton.gameObject.SetActive(!wave && tool.Current == PathTool.Mode.Off && !buildMenu.IsBusy);
    }

    private void Open()
    {
        buildMenu.CloseAll();
        tool.Begin(PathTool.Mode.Draw);
    }

    // A tapped path opens the tool in erase mode with that piece picked, unless a wave runs or a building
    // is being placed.
    public bool TryOpenAt(Vector2Int cell)
    {
        if (waveHud.IsWaveActive || buildMenu.IsBusy || tool.Current != PathTool.Mode.Off || !tool.IsPath(cell))
            return false;
        buildMenu.CloseAll();
        tool.Pick(cell);
        return true;
    }

    // Tapping the half already in use keeps the route being previewed.
    private void Switch(PathTool.Mode mode)
    {
        if (tool.Current != mode) tool.Begin(mode);
    }

    private void Show()
    {
        PathTool.Mode mode = tool.Current;
        if (mode == PathTool.Mode.Off)
        {
            bar.SetActive(false);
            return;
        }

        modeSwitch.SetActive(mode != PathTool.Mode.Suggest);
        switch (mode)
        {
            case PathTool.Mode.Suggest:
                title.text = $"Navrhovaný chodník · {Pieces(tool.Pieces)}";
                confirm.Show("Postaviť", confirmIcon, buildColor, tool.CanConfirm, tool.Confirm);
                close.Show("Spravím sám", closeIcon, secondaryColor, true, tool.End);
                break;

            case PathTool.Mode.Erase:
                title.text = tool.Pieces > 0 ? $"Zmazať {Pieces(tool.Pieces)}" : "Ťahaj po chodníku, ktorý chceš zmazať";
                confirm.Show("Zmazať", eraseIcon, destructiveColor, tool.CanConfirm, tool.Confirm);
                close.Show("Zrušiť", closeIcon, secondaryColor, true, tool.End);
                break;

            default:
                title.text = tool.BlockedPieces > 0 ? "Tadiaľ chodník neprejde"
                    : tool.Pieces > 0 ? $"Nový chodník · {Pieces(tool.Pieces)}"
                    : "Ťahaj prstom po ostrove";
                confirm.Show("Postaviť", confirmIcon, buildColor, tool.CanConfirm, tool.Confirm);
                close.Show("Zrušiť", closeIcon, secondaryColor, true, tool.End);
                break;
        }

        // Confirm waits until something is drawn or picked.
        confirm.gameObject.SetActive(tool.Pieces > 0);
        StyleTab(drawTab, mode == PathTool.Mode.Draw, buildColor);
        StyleTab(eraseTab, mode == PathTool.Mode.Erase, destructiveColor);
        bar.SetActive(true);
    }

    // The mode in use is filled with its colour, the other half stays plain.
    private void StyleTab(Button tab, bool active, Color fill)
    {
        tab.image.color = active ? fill : idleTabFill;
        Color content = active ? activeTabText : idleTabText;
        foreach (Graphic graphic in tab.GetComponentsInChildren<Graphic>(true))
            if (graphic != tab.image) graphic.color = content;
    }

    // Slovak plural: 1 diel, 2-4 diely, 5 and more dielov.
    public static string Pieces(int count)
    {
        if (count == 1) return "1 diel";
        return count >= 2 && count <= 4 ? $"{count} diely" : $"{count} dielov";
    }
}
