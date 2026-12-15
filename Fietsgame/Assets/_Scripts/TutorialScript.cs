using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

// Wat de speler kan doen. De tutorial bepaalt welke hiervan op dit moment mag.
public enum TutorialAction { None, Left, Right, Jump, Slide }

public class TutorialScript : MonoBehaviour
{
    [Header("Tutorial Settings")]
    public GameObject UIHolder;
    public Transform img;
    public TextMeshProUGUI text;

    public float slowWorldSpeed;

    public float smallScaleLimit;
    public float largeScaleLimit;

    public float scaleSpeed;
    [Tooltip("w = springen, a = links, d = rechts, s = sliden")]
    public string requiredInput;

    [Tooltip("Als de speler zo ver voorbij deze tutorial is zonder hem te activeren, telt hij als klaar (vangnet)")]
    public float passedDistance = 10f;

    [Header("Overslaan")]
    [Tooltip("Aan: na één keer de hele tutorial te hebben gedaan, wordt hij daarna overgeslagen (bijv. na af gaan)")]
    public bool skipAfterFirstTime = true;
    [Tooltip("Aan: dit onthouden ook als het spel wordt afgesloten. Uit: alleen zolang het spel open staat (handig als meerdere kinderen op dezelfde computer spelen)")]
    public bool rememberAfterClosingGame = false;

    private const string CompletedKey = "TutorialCompleted";
    private static bool completedThisSession;

    private float targetScale;
    private float currentLerpTime;

    private bool isTutorialActive;
    private bool isDone;

    // Alle tutorials in de scène. Zolang er één niet klaar is, kun je niet vrij bewegen.
    private static readonly List<TutorialScript> all = new List<TutorialScript>();
    private static TutorialScript current;
    private static Transform player;

    /// <summary>True zolang de tutorial nog bezig is (van het begin tot de laatste opdracht).</summary>
    public static bool TutorialRunning
    {
        get
        {
            foreach (var t in all)
                if (t != null && !t.isDone) return true;
            return false;
        }
    }

    /// <summary>Mag de speler deze actie nu doen? Tijdens de tutorial alleen de gevraagde actie, en alleen als erom gevraagd wordt.</summary>
    public static bool IsActionAllowed(TutorialAction action)
    {
        if (!TutorialRunning) return true;
        return current != null && current.isTutorialActive && current.RequiredAction == action;
    }

    /// <summary>Wordt aangeroepen door de speler als een actie echt uitgevoerd is.</summary>
    public static void NotifyActionUsed(TutorialAction action)
    {
        if (current != null && current.isTutorialActive && current.RequiredAction == action)
            current.ResetWorldSpeed();
    }

    public TutorialAction RequiredAction
    {
        get
        {
            switch (requiredInput.Trim().ToLower())
            {
                case "w": case "up": case "space": return TutorialAction.Jump;
                case "a": case "left": return TutorialAction.Left;
                case "d": case "right": return TutorialAction.Right;
                case "s": case "down": return TutorialAction.Slide;
                default: return TutorialAction.None;
            }
        }
    }

    private void Awake()
    {
        all.Add(this);
    }

    private void OnDestroy()
    {
        all.Remove(this);
        if (current == this) current = null;
    }

    private void Start()
    {
        targetScale = smallScaleLimit;
        isTutorialActive = false;

        // Al eens de hele tutorial gedaan? Dan overslaan
        if (skipAfterFirstTime && HasCompletedBefore())
            isDone = true;
    }

    private bool HasCompletedBefore()
    {
        if (completedThisSession) return true;
        return rememberAfterClosingGame && PlayerPrefs.GetInt(CompletedKey, 0) == 1;
    }

    // Als alle tutorials klaar zijn: onthouden dat de tutorial gespeeld is
    private void MarkDone()
    {
        isDone = true;
        if (TutorialRunning) return;

        completedThisSession = true;
        if (rememberAfterClosingGame)
        {
            PlayerPrefs.SetInt(CompletedKey, 1);
            PlayerPrefs.Save();
        }
    }

    [ContextMenu("Tutorial opnieuw laten zien (reset)")]
    private void ResetCompleted()
    {
        completedThisSession = false;
        PlayerPrefs.DeleteKey(CompletedKey);
        Debug.Log("Tutorial wordt de volgende keer weer getoond.");
    }

    private void Update()
    {
        // Vangnet: speler is hier al voorbij zonder dat de trigger afging
        if (!isDone && !isTutorialActive)
        {
            if (player == null)
            {
                var pc = FindAnyObjectByType<PlayerController>();
                if (pc != null) player = pc.transform;
            }
            var trigger = GetComponent<Collider>();
            float endZ = trigger != null ? trigger.bounds.max.z : transform.position.z;
            if (player != null && player.position.z > endZ + passedDistance)
                MarkDone();
        }

        // Tijdens de pauze geen toetsen lezen, anders gaat het spel vanzelf weer lopen
        if (!isTutorialActive || PauseMenu.IsPaused)
            return;

        currentLerpTime += Time.deltaTime * scaleSpeed;
        if (currentLerpTime >= 1f)
        {
            currentLerpTime = 0f;
            targetScale = (targetScale == smallScaleLimit) ? largeScaleLimit : smallScaleLimit;
        }

        float newScale = Mathf.Lerp(text.transform.localScale.x, targetScale, currentLerpTime);
        text.transform.localScale = new Vector3(newScale, newScale, newScale);

        // De tutorial gaat verder zodra de speler de gevraagde actie uitvoert
        // (zie NotifyActionUsed). Hier alleen een melding bij een verkeerde toets.
        if (Input.anyKeyDown && !Input.GetKeyDown(KeyCode.Escape) && !IsRequiredKeyDown())
        {
            Debug.Log("Invalid input. Please press the correct button.");
        }
    }

    private bool IsRequiredKeyDown()
    {
        switch (RequiredAction)
        {
            case TutorialAction.Jump: return Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.Space);
            case TutorialAction.Left: return Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow);
            case TutorialAction.Right: return Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow);
            case TutorialAction.Slide: return Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.DownArrow);
            default: return false;
        }
    }

    public void SlowDownWorld()
    {
        if (isDone) return;
        current = this;
        UIHolder.SetActive(true);
        Time.timeScale = slowWorldSpeed;
        isTutorialActive = true;
    }

    public void ResetWorldSpeed()
    {
        UIHolder.SetActive(false);
        Time.timeScale = 1f;
        isTutorialActive = false;
        if (current == this) current = null;
        MarkDone();
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            SlowDownWorld();
        }
    }
}
