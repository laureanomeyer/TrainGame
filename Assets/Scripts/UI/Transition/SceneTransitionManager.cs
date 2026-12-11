using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class SceneTransitionManager : MonoBehaviour
{
    public static SceneTransitionManager Instance { get; private set; }

    [Header("Transition Settings")]
    [SerializeField] private GameObject transitionRootCanvas;
    [SerializeField] private TMP_Text stationText;
    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField] private Image transitionImage;

    [Header("Settings")]
    [SerializeField] private float fadeDuration = 1f;
    [SerializeField] private float textFadeDuration = 1.5f;
    [SerializeField] private float textStayDuration = 1f;
    [Header("Wwise Scene Banks")]
    [SerializeField] private SceneBankEntry[] sceneBanks;

    private AK.Wwise.Bank currentSceneBank;
    private bool isTransitioning;
    private Material fadeMaterial;
    private readonly int AlphaId = Shader.PropertyToID("_Alpha");

    private void Awake()
    {
        #region Singleton
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
        #endregion

        HideTransitionInstantly();
        if (transitionImage == null) return;

        fadeMaterial = new Material(transitionImage.material);
        transitionImage.material = fadeMaterial;
    }
    private void Start()
    {
        string currentScene = SceneManager.GetActiveScene().name;
        LoadSceneBank(currentScene);
    }

    private void OnDestroy()
    {
        if (fadeMaterial != null) Destroy(fadeMaterial);
    }
        private AK.Wwise.Bank GetSceneBank(string sceneName)
    {
        foreach (SceneBankEntry entry in sceneBanks)
        {
            if (entry.sceneName == sceneName)
                return entry.bank;
        }

        return null;
    }

    private void LoadSceneBank(string sceneName)
    {
        AK.Wwise.Bank nextBank = GetSceneBank(sceneName);

        if (nextBank == null)
        {
            Debug.Log($"No scene-specific bank assigned to {sceneName}");
            return;
        }

        if (currentSceneBank != null && currentSceneBank.Equals(nextBank))
            return;

        nextBank.Load();

        if (currentSceneBank != null)
            currentSceneBank.Unload();

        currentSceneBank = nextBank;
    }

    public void TransitionToScene(string sceneName, SceneTransitionType transitionType, CursorType newSceneCursor)
    {
        if (isTransitioning) return;

        StartCoroutine(TransitionCoroutine(sceneName, transitionType, newSceneCursor));
    }

    private IEnumerator TransitionCoroutine(string sceneName, SceneTransitionType transitionType, CursorType newSceneCursor)
    {
        isTransitioning = true;

        if (transitionRootCanvas != null)
        {
            transitionRootCanvas.SetActive(true);
        }

        if (canvasGroup != null)
        {
            canvasGroup.blocksRaycasts = true;
            canvasGroup.interactable = true;
        }

        if (stationText != null)
        {
            stationText.raycastTarget = true;
        }

        stationText.text = GetTransitionText(transitionType);

        Coroutine imageFadeIn = StartCoroutine(FadeImage(0f, 1f));
        Coroutine textFadeIn = StartCoroutine(FadeText(0f, 1f));
        yield return imageFadeIn;
        yield return textFadeIn;

        yield return new WaitForSecondsRealtime(textStayDuration);

        yield return FadeText(1f, 0f);

        // Cargar el banco de la escena de destino antes de entrar.
        LoadSceneBank(sceneName);

        AsyncOperation operation = SceneManager.LoadSceneAsync(sceneName);

        while (!operation.isDone)
        {
            yield return null;
        }
        LogAudioListeners();

        if (GameManager.Instance != null)
        {
            GameManager.Instance.FinishSceneChange(newSceneCursor);
        }

        yield return FadeImage(1f, 0f);

        HideTransitionInstantly();

        isTransitioning = false;
    }

    private IEnumerator FadeImage(float from, float to)
    {
        float timer = 0f;

        while (timer < fadeDuration)
        {
            timer += Time.unscaledDeltaTime;
            float t = timer / fadeDuration;

            SetFadeAlpha(Mathf.Lerp(from, to, t));

            yield return null;
        }

        SetFadeAlpha(to);
    }

    private IEnumerator FadeText(float from, float to)
    {
        float timer = 0f;

        while (timer < textFadeDuration)
        {
            timer += Time.unscaledDeltaTime;
            float t = timer / textFadeDuration;

            SetTextAlpha(Mathf.Lerp(from, to, t));

            yield return null;
        }

        SetTextAlpha(to);
    }

    private void SetFadeAlpha(float alpha)
    {
        if (fadeMaterial == null) return;

        fadeMaterial.SetFloat(AlphaId, alpha);
    }

    private void SetTextAlpha(float alpha)
    {
        if (stationText == null) return;

        Color color = stationText.color;
        color.a = alpha;
        stationText.color = color;
    }

    private string GetTransitionText(SceneTransitionType transitionType)
    {
        int currentLevel = 1;

        if (GameManager.Instance != null && GameManager.Instance.Session != null)
        {
            currentLevel = GameManager.Instance.GetCurrentLevel();
        }

        switch (transitionType)
        {
            case SceneTransitionType.StartingRun:
                {
                    string nextStationName = GameManager.Instance != null
                        ? GameManager.Instance.GetStationNameByLevel(currentLevel + 1)
                        : "Unknown station";

                    return $"Trail {currentLevel}, bound for {nextStationName}...";
                }

            case SceneTransitionType.EndingRun:
                {
                    string arrivedStationName = GameManager.Instance != null
                        ? GameManager.Instance.GetStationNameByLevel(currentLevel)
                        : "Unknown station";

                    return $"Route completed! Arriving at {arrivedStationName}...";
                }

            case SceneTransitionType.MainMenu:
                return "Heading back to the main menu...";

            case SceneTransitionType.Final:
                return "The journey ends...";

            case SceneTransitionType.Cinematic:
                return "";

            default:
                return "Loading...";
        }
    }

    private void HideTransitionInstantly()
    {
        SetFadeAlpha(0f);
        SetTextAlpha(0f);

        if (canvasGroup != null)
        {
            canvasGroup.blocksRaycasts = false;
            canvasGroup.interactable = false;
        }

        if (stationText != null)
        {
            stationText.raycastTarget = false;
        }

        if (transitionRootCanvas != null)
        {
            transitionRootCanvas.SetActive(false);
        }
    }


    //DEBUG
    void LogAudioListeners()
    {
        AudioListener[] listeners = FindObjectsByType<AudioListener>(FindObjectsSortMode.None);
    }


}

[System.Serializable]
public class SceneBankEntry
{
    public string sceneName;
    public AK.Wwise.Bank bank;
}