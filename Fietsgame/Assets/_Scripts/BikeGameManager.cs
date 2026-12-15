using UnityEngine;
using UnityEngine.SceneManagement;

public class BikeGameManager : MonoBehaviour
{
    public static BikeGameManager Instance;

    [Header("Game State")]
    public bool hasStarted = false;
    public bool isGameOver = false;

    [Tooltip("Naam van de scène die geladen wordt als je af bent")]
    public string gameOverSceneName = "GameOver";

    void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
            SceneManager.sceneLoaded += OnSceneLoaded;
        }
        else
        {
            Destroy(gameObject);
        }
    }

    void OnDestroy()
    {
        if (Instance == this)
            SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    void Start()
    {
        StartGame();
    }

    // Dit object blijft bestaan tussen scènes. Zonder dit bleef "game over" van het
    // vorige potje hangen, waardoor je bij een volgende botsing niet meer af ging.
    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != gameOverSceneName)
            StartGame();
    }

    public void StartGame()
    {
        hasStarted = true;
        isGameOver = false;
    }

    public void EndGame()
    {
        if (isGameOver) return; // prevent double-triggering

        hasStarted = false;
        isGameOver = true;

        Debug.Log("Game Over!");

        // Load your Game Over scene
        SceneManager.LoadScene(gameOverSceneName);
    }
}
