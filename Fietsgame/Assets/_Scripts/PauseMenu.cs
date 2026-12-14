using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Pauzemenu: druk op Esc tijdens het spelen. Het menu wordt in dezelfde stijl als het
// startmenu opgebouwd (whiteboard, memo-knoppen, Comica Boom), zodat je in de scène
// alleen dit script met de drie plaatjes/lettertype hoeft te hebben.
public class PauseMenu : MonoBehaviour
{
    public static bool IsPaused { get; private set; }

    [Header("Stijl (zelfde als het startmenu)")]
    public Sprite whiteboardSprite;
    public Sprite buttonSprite;
    public TMP_FontAsset font;
    public Color continueColor = new Color(0.61f, 1f, 0.6f, 1f);
    public Color stopColor = new Color(1f, 0.643f, 0.6f, 1f);
    public Color buttonTextColor = new Color(0.196f, 0.196f, 0.196f, 1f);

    [Header("Teksten")]
    public string title = "Pauze";
    public string continueText = "Doorgaan";
    public string stopText = "Stoppen";

    [Header("Stoppen")]
    [Tooltip("Naar deze scène ga je als je op Stoppen klikt")]
    public string stopSceneName = "MainMenu";

    private GameObject menuRoot;
    private float timeScaleBeforePause = 1f;
    private CursorLockMode cursorLockBeforePause;
    private bool cursorVisibleBeforePause;
    private PlayerController player;

    private void Awake()
    {
        IsPaused = false;
        BuildMenu();
        menuRoot.SetActive(false);
    }

    private void OnDestroy()
    {
        // Nooit een bevroren spel achterlaten als de scène wisselt
        if (IsPaused)
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
            IsPaused = false;
        }
    }

    private void Update()
    {
        if (Keyboard.current == null || !Keyboard.current.escapeKey.wasPressedThisFrame) return;

        if (IsPaused) Resume();
        else if (CanPause()) Pause();
    }

    private bool CanPause()
    {
        // Niet pauzeren als het spel al afgelopen is
        if (ScoreManager.Instance != null && !ScoreManager.Instance.isRunning) return false;
        if (Time.timeScale == 0f) return false; // bijv. het "fiets af"-scherm
        return true;
    }

    public void Pause()
    {
        if (IsPaused) return;
        IsPaused = true;

        timeScaleBeforePause = Time.timeScale; // kan lager dan 1 zijn tijdens de tutorial
        Time.timeScale = 0f;
        AudioListener.pause = true;

        cursorLockBeforePause = Cursor.lockState;
        cursorVisibleBeforePause = Cursor.visible;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        // Speler-input uit, anders wissel je tijdens de pauze van baan of spring je
        if (player == null) player = FindAnyObjectByType<PlayerController>();
        if (player != null) player.enabled = false;

        EnsureEventSystem();
        menuRoot.SetActive(true);
    }

    public void Resume()
    {
        if (!IsPaused) return;
        IsPaused = false;

        menuRoot.SetActive(false);
        if (player != null) player.enabled = true;

        Cursor.lockState = cursorLockBeforePause;
        Cursor.visible = cursorVisibleBeforePause;

        AudioListener.pause = false;
        Time.timeScale = timeScaleBeforePause;
    }

    public void StopGame()
    {
        IsPaused = false;
        Time.timeScale = 1f;
        AudioListener.pause = false;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        SceneManager.LoadScene(stopSceneName);
    }

    // ---------------------------------------------------------------
    // Opbouw van het menu
    // ---------------------------------------------------------------

    private void BuildMenu()
    {
        // Canvas over alles heen, zelfde schaalinstellingen als een normaal 1920x1080-menu
        menuRoot = new GameObject("PauseMenuCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        menuRoot.transform.SetParent(transform, false);
        var canvas = menuRoot.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 1000;
        var scaler = menuRoot.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        // Donkere laag over het spel
        var dim = CreateImage("Dim", menuRoot.transform, null, new Color(0f, 0f, 0f, 0.55f));
        Stretch(dim.rectTransform);

        // Whiteboard
        var board = CreateImage("Whiteboard", menuRoot.transform, whiteboardSprite, Color.white);
        board.preserveAspect = true;
        board.rectTransform.sizeDelta = new Vector2(1400f, 780f);

        // Titel
        var titleText = CreateText("Title", board.transform, title, 150f, Color.black);
        titleText.rectTransform.anchoredPosition = new Vector2(0f, 235f);
        titleText.rectTransform.sizeDelta = new Vector2(1000f, 180f);

        // Knoppen (memo-briefjes)
        CreateButton("DoorgaanButton", board.transform, continueText, continueColor, new Vector2(-300f, -95f), Resume);
        CreateButton("StoppenButton", board.transform, stopText, stopColor, new Vector2(300f, -95f), StopGame);
    }

    private void CreateButton(string name, Transform parent, string label, Color color, Vector2 position, UnityEngine.Events.UnityAction onClick)
    {
        var img = CreateImage(name, parent, buttonSprite, color);
        img.rectTransform.sizeDelta = new Vector2(380f, 380f);
        img.rectTransform.anchoredPosition = position;

        var button = img.gameObject.AddComponent<Button>();
        button.targetGraphic = img;
        var colors = button.colors; // zelfde als in het startmenu
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(0.96f, 0.96f, 0.96f, 1f);
        colors.pressedColor = new Color(0.78f, 0.78f, 0.78f, 1f);
        colors.selectedColor = new Color(0.96f, 0.96f, 0.96f, 1f);
        colors.fadeDuration = 0.1f;
        button.colors = colors;
        button.onClick.AddListener(onClick);

        // Klein beetje schuin, net als een opgeplakt briefje
        img.rectTransform.localRotation = Quaternion.Euler(0f, 0f, position.x < 0 ? 3f : -3f);

        var text = CreateText("Text", img.transform, label, 64f, buttonTextColor);
        Stretch(text.rectTransform);
        text.rectTransform.offsetMin = new Vector2(25f, 40f);  // briefje heeft rechtsonder een omgekrulde hoek
        text.rectTransform.offsetMax = new Vector2(-45f, -40f);
        text.enableAutoSizing = true;
        text.fontSizeMin = 30f;
        text.fontSizeMax = 64f;
    }

    private Image CreateImage(string name, Transform parent, Sprite sprite, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        return img;
    }

    private TextMeshProUGUI CreateText(string name, Transform parent, string content, float size, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var text = go.GetComponent<TextMeshProUGUI>();
        if (font != null) text.font = font;
        text.text = content;
        text.fontSize = size;
        text.color = color;
        text.alignment = TextAlignmentOptions.Center;
        text.raycastTarget = false;
        return text;
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    private static void EnsureEventSystem()
    {
        if (EventSystem.current != null) return;
        new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
    }
}
