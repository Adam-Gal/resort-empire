using System.Globalization;
using TMPro;
using UnityEngine;

// autoupdates one resource info
public class ResourceCounterUI : MonoBehaviour
{
    [SerializeField] private ResourceType resourceType = ResourceType.Money;
    [SerializeField] private TMP_Text amountText;

    //Show 12.5K instead of 12 500
    [SerializeField] private bool abbreviate = true;

    //Show max amount for resources with a cap
    [SerializeField] private bool showCap = false;

    //Written before the amount, like "Reputácia  "
    [SerializeField] private string prefix = "";

    private void OnEnable()
    {
        ResourceManager manager = ResourceManager.Instance;
        if (manager == null) return;

        manager.ResourceChanged += OnResourceChanged;

        Refresh(manager.GetAmount(resourceType));
    }

    private void OnDisable()
    {
        if (ResourceManager.Instance != null)
            ResourceManager.Instance.ResourceChanged -= OnResourceChanged;
    }

    private void OnResourceChanged(ResourceType type, long newAmount, long delta)
    {
        if (type == resourceType) Refresh(newAmount);
    }

    private void Refresh(long amount)
    {
        if (amountText == null) return;

        string text = abbreviate ? Abbreviate(amount) : Full(amount);

        GameResource resource = ResourceManager.Instance != null ? ResourceManager.Instance.GetResource(resourceType) : null;
        if (showCap && resource != null && resource.HasCap)
            text += "/" + (abbreviate ? Abbreviate(resource.MaxAmount) : Full(resource.MaxAmount));

        amountText.text = prefix + text;
    }

    private static readonly NumberFormatInfo Spaces = new NumberFormatInfo { NumberGroupSeparator = "\u00A0" };

    // The whole number with thousands apart by a space that never breaks the line: 12 500.
    public static string Full(long value) => value.ToString("#,0", Spaces);

    public static string Abbreviate(long value)
    {
        if (value < 1000) return value.ToString();
        if (value < 1000000) return Truncate(value, 1000) + "K";
        if (value < 1000000000) return Truncate(value, 1000000) + "M";
        return Truncate(value, 1000000000) + "B";
    }

    // Whether the abbreviated number is the whole value, with nothing cut off.
    public static bool IsExact(long value)
    {
        if (value < 1000) return true;
        long unit = value < 1000000 ? 1000 : value < 1000000000 ? 1000000 : 1000000000;
        return value % (unit / 10) == 0;
    }

    private static string Truncate(long value, long unit)
    {
        long tenths = value / (unit / 10);
        return (tenths / 10d).ToString("0.#");
    }
}
