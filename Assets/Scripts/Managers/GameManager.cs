using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

[DefaultExecutionOrder(-100)]
public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    [Header("Base Data")]
    [SerializeField] private LocomotiveStatsSO baseStats;
    [SerializeField] private LocomotiveStatsSO baseMultStats;


    [Header("Stations")]
    [SerializeField] private StationRouteSO stationRoute;

    private int lastStation;

    [Header("Cursor")]
    [SerializeField] private Texture2D cursorTexture;
    [SerializeField] private Vector2 hotSpot;

    [Header("Wwise Music")]
    [SerializeField] private AK.Wwise.Event playMusicEvent;
    [SerializeField] private AK.Wwise.Event stopMusicEvent;

    [SerializeField] private AK.Wwise.State menuState;
    [SerializeField] private AK.Wwise.State gameplayState;
    [SerializeField] private AK.Wwise.State shopState;

    [SerializeField] private AK.Wwise.Bank musicBank;
    [SerializeField] private AK.Wwise.Bank uiBank;

    [SerializeField] private AK.Wwise.Switch woodFootsteps;
    [SerializeField] private AK.Wwise.Switch metalFootsteps;


    private bool musicStarted = false;
    public RunResult LastRunResult { get; private set; } = RunResult.None;
    public GameState CurrentState { get; private set; }
    public GameSession Session { get; private set; }

    private bool gameEnded;
    private bool isChangingScene;
    private CursorType currentCursor;

    private GameState stateAfterTransition;
    public bool IsGameplayState => CurrentState == GameState.Gameplay || CurrentState == GameState.Tutorial;
    public bool IsTransitioning => CurrentState == GameState.Transition;
    public bool IsTutorial => SceneManager.GetActiveScene().name == "2. Tutorial";
    public bool IsGameplayScene => SceneManager.GetActiveScene().name == "2. Tutorial" || SceneManager.GetActiveScene().name == "3. Trail" || SceneManager.GetActiveScene().name == "4. Station";
    public bool IsInShop => SceneManager.GetActiveScene().name == "4. Station";
    public bool IsInCombat => SceneManager.GetActiveScene().name == "2. Tutorial" || SceneManager.GetActiveScene().name == "3. Trail";

    private const string SceneMainMenu = "1. Main Menu";
    private const string SceneIntroCinematic = "1.5 Intro Cinematic";
    private const string SceneTutorial = "2. Tutorial";
    private const string SceneRun = "3. Trail";
    private const string SceneShop = "4. Station";
    private const string SceneVictoryCinematic = "4.5 Victory Cinematic";
    private const string SceneFinal = "5. Ending";

    private void Awake()
    {
        #region Singleton
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        PlayerPrefs.SetInt("TutorialCompleted", 0);
        PlayerPrefs.SetInt("ShopTutorialCompleted", 0);

        Instance = this;
        DontDestroyOnLoad(gameObject);
        #endregion

        CurrentState = GameState.Menu;
        stateAfterTransition = GameState.Menu;

        Session = new GameSession(baseStats, baseMultStats);
        lastStation = stationRoute.StationCount;

        EventBus.Subscribe<OnShowCursorEvent>(ChangeCursorEvent);

        Cursor.SetCursor( cursorTexture, hotSpot, CursorMode.ForceSoftware );
        musicBank.Load();
        uiBank.Load();

    }

    private void Start()
    {
        musicBank.Load();
        uiBank.Load();


        Debug.Log("MusicBank Load ejecutado");

        UpdateMusicState();

        Debug.Log($"Current State: {CurrentState}");

        uint playingId = playMusicEvent.Post(gameObject);

        Debug.Log($"Play_GameStates Playing ID: {playingId}");

        musicStarted = playingId != 0;
    }
    private void OnDestroy()
    {
        EventBus.Unsubscribe<OnShowCursorEvent>(ChangeCursorEvent);
    }

    public void ChangeGameState(GameState state)
    {
        CurrentState = state;
    }

    public bool IsFinalStation()
    {
        return Session._SessionConfig.CurrentLevel >= lastStation;
    }

    public int GetCurrentLevel()
    {
        if (Session != null && Session._SessionConfig != null)
        {
            return Session._SessionConfig.CurrentLevel;
        }
        return 1;
    }

    public string GetStationNameByLevel(int level)
    {
        if (stationRoute == null)
        {
            return "Unknown station";
        }

        return stationRoute.GetStationNameByLevel(level);
    }

    public void EnterTransitionState()
    {
        CurrentState = GameState.Transition;
    }
    private void UpdateMusicState()
    {
        if (CurrentState == GameState.Gameplay || CurrentState == GameState.Tutorial)
        {
            gameplayState.SetValue();
        }
        else if (IsInShop)
        {
            shopState.SetValue();
        }
        else if (CurrentState == GameState.Menu)
        {
            menuState.SetValue();
        }
    }

    public void SkipRun()
    {
        Session._SessionConfig.AdvanceRun();
        Session.ClearStatsSystem();

        ChangeScene(SceneShop, SceneTransitionType.EndingRun, GameState.UI, CursorType.Real);
    }

    public void GoToIntroCinematic()
    {
        if (isChangingScene) return;

        gameEnded = false;
        LastRunResult = RunResult.None;

        ChangeScene(SceneIntroCinematic, SceneTransitionType.Cinematic, GameState.Cinematic, CursorType.HiddenAndFrozen);
    }

    public void FinishIntroCinematic()
    {
        GoToTutorial();
    }

    public void FinishVictoryCinematic()
    {
        if (isChangingScene) return;

        ChangeScene(SceneFinal, SceneTransitionType.Final, GameState.Menu, CursorType.Real);
        ShowCursor(CursorType.Real);
    }

    public void GoToStore()
    {
        if (isChangingScene) return;

        Session._SessionConfig.AdvanceRun();
        Session.ClearStatsSystem();

        ChangeScene(SceneShop, SceneTransitionType.EndingRun, GameState.UI, CursorType.Real);
        ShowCursor(CursorType.Gameplay);
    }

    public void GoToRun()
    {
        if (isChangingScene) return;

        Session.ClearStatsSystem();

        ChangeScene(SceneRun, SceneTransitionType.StartingRun, GameState.Gameplay, CursorType.Gameplay);
        ShowCursor(CursorType.Gameplay);
    }

    public void GoToMainMenu()
    {
        if (isChangingScene) return;

        gameEnded = false;
        LastRunResult = RunResult.None;

        ChangeScene(SceneMainMenu, SceneTransitionType.MainMenu, GameState.Menu, CursorType.Real);
        ShowCursor(CursorType.Real);

        EndSession();
    }
    public void GoToTutorial()
    {
        if (isChangingScene) return;

        gameEnded = false;
        LastRunResult = RunResult.None;

        ChangeScene(SceneTutorial, SceneTransitionType.Generic, GameState.Tutorial, CursorType.HiddenAndFrozen);
    }

    public void Defeat()
    {
        if (gameEnded) return;

        gameEnded = true;
        LastRunResult = RunResult.Defeat;

        Time.timeScale = 1f;

        SceneManager.LoadScene(SceneFinal);
        ShowCursor(CursorType.Real);
    }

    public void Victory()
    {
        if (gameEnded) return;

        gameEnded = true;
        LastRunResult = RunResult.Victory;

        Time.timeScale = 1f;

        ChangeScene(SceneVictoryCinematic, SceneTransitionType.Cinematic, GameState.Cinematic, CursorType.HiddenAndFrozen);
        ShowCursor(CursorType.HiddenAndFrozen);
    }

    public void StartNewSession()
    {
        if (isChangingScene) 
        {
            Debug.Log("Cambiando de escena");
            return;
        }

        gameEnded = false;
        LastRunResult = RunResult.None;

        Session = new GameSession(baseStats, baseMultStats);

        if (PlayerPrefs.GetInt("TutorialCompleted") != 0) GoToRun();
        else GoToIntroCinematic();
    }

    public void EndSession()
    {
        gameEnded = false;
        LastRunResult = RunResult.None;

        Session = new GameSession(baseStats, baseMultStats);
    }

    private void ChangeScene(string sceneName, SceneTransitionType transitionType, GameState nextState, CursorType nextSceneCursor)
    {
        isChangingScene = true;

        stateAfterTransition = nextState;
        CurrentState = GameState.Transition;

        Resources.UnloadUnusedAssets();
        GC.Collect();

        Debug.Log(sceneName + ", " + transitionType + ", " + nextSceneCursor);
        SceneTransitionManager.Instance.TransitionToScene(sceneName, transitionType, nextSceneCursor);    
    }

    public void FinishSceneChange(CursorType newSceneCursor)
    {
        isChangingScene = false;
        CurrentState = stateAfterTransition;

    if (CurrentState == GameState.Cinematic)
    {
        if (musicStarted)
        {
            stopMusicEvent.Post(gameObject);
            musicStarted = false;
        }
    }
    else
    {
        UpdateMusicState();

        if (!musicStarted)
        {
            playMusicEvent.Post(gameObject);
            musicStarted = true;
        }
    }

        currentCursor = newSceneCursor;
    }
    public CursorType GetCurrentCursor()
    {
        return currentCursor;
    }

    public void ChangeCursorEvent(OnShowCursorEvent showCursorEvent)
    {
        ShowCursor(showCursorEvent.Cursor);
    }

    private void ShowCursor(CursorType cursor)
    {
        currentCursor = cursor;

        switch (cursor)
        {
            case CursorType.Real:
            case CursorType.RealAndFrozen:
                Cursor.visible = true;
                EventBus.Publish(new OnShowGameplayCursorEvent(false));
                break;
            case CursorType.Gameplay:
                Cursor.visible = false;
                EventBus.Publish(new OnShowGameplayCursorEvent(true));
                break;
            case CursorType.HiddenAndFrozen:
            case CursorType.HiddenAndMoveable:
                Cursor.visible = false;
                EventBus.Publish(new OnShowGameplayCursorEvent(false));
                break;
        }

    }
}