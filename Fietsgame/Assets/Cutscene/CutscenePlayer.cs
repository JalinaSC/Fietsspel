using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Video;

/// <summary>
/// Speelt de intro-cutscene (MP4) af en laadt daarna de game-scene.
/// Gebruik:
///  1. Maak een nieuwe scene "Intro" met alleen een Camera.
///  2. Zet dit script op de Camera.
///  3. Sleep cutscene.mp4 (in je Assets) naar het veld "Clip".
///  4. Vul bij "Game Scene" de naam van je game-scene in en zet beide scenes in File > Build Profiles (Scene List),
///     met "Intro" bovenaan.
/// Overslaan kan met spatie, Enter, Escape, een muisklik of een tik op het scherm.
/// </summary>
[RequireComponent(typeof(Camera))]
public class CutscenePlayer : MonoBehaviour
{
    [SerializeField] private VideoClip clip;
    [SerializeField] private string gameScene = "Game";
    [SerializeField] private bool allowSkip = true;
    [Tooltip("Wacht even voordat overslaan kan, zodat een per ongeluk ingedrukte toets de video niet meteen stopt.")]
    [SerializeField] private float skipDelay = 0.5f;
    [Tooltip("Zoveel seconden vóór het einde van de video al naar de game gaan (haalt zwarte frames aan het eind weg). Hoger = korter zwart.")]
    [SerializeField] private float cutOffEnd = 1f;

    private VideoPlayer player;
    private bool loading;
    private AsyncOperation gameLoad;

    private void Awake()
    {
        var cam = GetComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;


        player = gameObject.AddComponent<VideoPlayer>();
        player.playOnAwake = false;
        player.isLooping = false;
        player.renderMode = VideoRenderMode.CameraNearPlane;
        player.targetCamera = cam;
        player.aspectRatio = VideoAspectRatio.FitInside;
        player.audioOutputMode = VideoAudioOutputMode.Direct;
        player.clip = clip;
        player.loopPointReached += _ => LoadGame();
        player.errorReceived += (_, msg) => { Debug.LogWarning("Cutscene error: " + msg); LoadGame(); };
    }

    private void Start()
    {
        if (clip == null) { LoadGame(); return; }

        // Video zo snel mogelijk starten: geen andere laadactie tegelijk.
        player.started += _ => StartBackgroundLoad();
        player.Play();
    }

    // Pas als de video al speelt de game-scene op de achtergrond laden,
    // zodat er na de cutscene geen lang zwart scherm is.
    private void StartBackgroundLoad()
    {
        if (gameLoad != null || loading) return;
        Application.backgroundLoadingPriority = ThreadPriority.Normal; // snel genoeg klaar vóór einde video
        gameLoad = SceneManager.LoadSceneAsync(gameScene);
        gameLoad.allowSceneActivation = false;
    }

    private void Update()
    {
        // Eerder naar de game gaan, zodat het zwart aan het einde van de video wegvalt.
        if (!loading && player != null && player.isPlaying && cutOffEnd > 0f &&
            player.length > 0 && player.time >= player.length - cutOffEnd)
        {
            LoadGame();
            return;
        }

        if (!allowSkip || loading || Time.timeSinceLevelLoad < skipDelay) return;
        if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) ||
            Input.GetKeyDown(KeyCode.Escape) || Input.GetMouseButtonDown(0) ||
            (Input.touchCount > 0 && Input.GetTouch(0).phase == TouchPhase.Began))
        {
            LoadGame();
        }
    }

    private void LoadGame()
    {
        if (loading) return;
        loading = true;
        // Niet Stop() gebruiken: dat wist het beeld en geeft een zwart scherm.
        // Pauzeren houdt het laatste frame zichtbaar tot de game-scene er is.
        if (player != null)
        {
            player.Pause();
            player.SetDirectAudioMute(0, true);
        }
        Application.backgroundLoadingPriority = ThreadPriority.High; // rest zo snel mogelijk afmaken
        if (gameLoad != null) gameLoad.allowSceneActivation = true; // scene is al (bijna) geladen
        else SceneManager.LoadScene(gameScene);
    }
}
