using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[System.Serializable]
public class CollectiblePopupInfo
{
    public string prefabName;
    public string displayName;
    [TextArea] public string description;
    [Tooltip("Optioneel: eigen plaatje. Leeg = er wordt automatisch een plaatje van het 3D-model gemaakt")]
    public Sprite icon;
}

public class PopupManager : MonoBehaviour
{
    public static PopupManager Instance;

    public GameObject popupPanel;
    public TextMeshProUGUI popupText;
    public float showSeconds = 3f;
    public List<CollectiblePopupInfo> infos;

    [Header("Plaatje")]
    [Tooltip("Optioneel: een eigen RawImage in de popup. Leeg = wordt automatisch links van de tekst gemaakt")]
    public RawImage popupIcon;
    public float iconSize = 90f;
    public float iconSpacing = 15f;

    private Coroutine currentRoutine;
    private Vector2 textStartPosition;
    private bool iconCreatedByScript;

    void Awake()
    {
        Instance = this;
        if (popupText != null) textStartPosition = popupText.rectTransform.anchoredPosition;
    }

    public void ShowCollectible(string prefabName) => ShowCollectible(prefabName, null);

    // source = het opgepakte object, daar wordt het plaatje van gemaakt
    public void ShowCollectible(string prefabName, GameObject source)
    {
        string message = prefabName;
        CollectiblePopupInfo found = null;
        foreach (var info in infos)
        {
            if (info.prefabName == prefabName)
            {
                found = info;
                message = string.IsNullOrWhiteSpace(info.description)
                    ? info.displayName
                    : info.displayName + "\n" + info.description;
                break;
            }
        }

        Texture icon = null;
        if (found != null && found.icon != null) icon = found.icon.texture;
        else if (source != null) icon = CollectibleIconRenderer.GetIcon(prefabName, source);

        Show(message, icon);
    }

    public void Show(string message) => Show(message, null);

    public void Show(string message, Texture icon)
    {
        if (currentRoutine != null) StopCoroutine(currentRoutine);
        currentRoutine = StartCoroutine(ShowRoutine(message, icon));
    }

    private IEnumerator ShowRoutine(string message, Texture icon)
    {
        popupText.text = message;
        SetIcon(icon);
        popupPanel.SetActive(true);
        yield return new WaitForSecondsRealtime(showSeconds);
        popupPanel.SetActive(false);
    }

    private void SetIcon(Texture icon)
    {
        RectTransform textRect = popupText.rectTransform;

        if (icon == null)
        {
            if (popupIcon != null) popupIcon.gameObject.SetActive(false);
            if (iconCreatedByScript) textRect.anchoredPosition = textStartPosition;
            return;
        }

        if (popupIcon == null) CreateIcon();

        popupIcon.texture = icon;
        popupIcon.gameObject.SetActive(true);

        // Alleen zelf de plek bepalen als het plaatje door dit script is gemaakt
        if (!iconCreatedByScript) return;

        // Plaatje + tekst samen in het midden: tekst iets naar rechts, plaatje er links naast
        popupText.ForceMeshUpdate();
        float textWidth = Mathf.Min(popupText.GetPreferredValues(popupText.text).x, textRect.rect.width);
        float total = iconSize + iconSpacing + textWidth;

        textRect.anchoredPosition = textStartPosition + new Vector2((iconSize + iconSpacing) * 0.5f, 0f);

        RectTransform iconRect = popupIcon.rectTransform;
        iconRect.anchorMin = iconRect.anchorMax = textRect.anchorMin;
        iconRect.pivot = new Vector2(0.5f, 0.5f);
        iconRect.sizeDelta = new Vector2(iconSize, iconSize);
        iconRect.anchoredPosition = textStartPosition + new Vector2(-total * 0.5f + iconSize * 0.5f, 0f);
    }

    private void CreateIcon()
    {
        var go = new GameObject("PopupIcon", typeof(RectTransform), typeof(RawImage));
        go.transform.SetParent(popupText.transform.parent, false);
        popupIcon = go.GetComponent<RawImage>();
        popupIcon.raycastTarget = false;
        iconCreatedByScript = true;
    }
}
