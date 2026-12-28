using UnityEngine;

public class SceneRunController : MonoBehaviour
{
    private float sceneDuration;
    private float currentTime;
    private bool runFinished;
    private bool runStarted = true;
    private RunResult pendingResult = RunResult.None;

    // Cuando la montaña ya está en la cadena, el timer se ajusta para terminar cuando ella lo indique.
    private float? syncedTimeUntilEnd;

    [Header("Cinematic")]
    [SerializeField] private CinematicSystem cinematicSystem;

    public float Progress => 1f - Mathf.Clamp01(currentTime / sceneDuration);
    public float RemainingTime => currentTime;

    private void Awake()
    {
        var sessionConfig = ServiceLocator.Get<SessionConfig>();
        sceneDuration = sessionConfig.RunDurantion;
        currentTime = sceneDuration;
        runFinished = false;

        EventBus.Subscribe<OnSetTimerStartedEvent>(CallSetRunStartedEvent);
        EventBus.Subscribe<OnRunEndedEvent>(CallRunEndedEvent);

        if (cinematicSystem != null)
            cinematicSystem.OnCinematicFinished += FinishTrail;

        ServiceLocator.Register<SceneRunController>(this);
    }

    private void OnDestroy()
    {
        EventBus.Unsubscribe<OnSetTimerStartedEvent>(CallSetRunStartedEvent);
        EventBus.Unsubscribe<OnRunEndedEvent>(CallRunEndedEvent);

        if (cinematicSystem != null)
            cinematicSystem.OnCinematicFinished -= FinishTrail;

        ServiceLocator.Unregister<SceneRunController>();
    }

    /// <summary>
    /// Fija en cuántos segundos tiene que terminar el timer. El timer se acelera o frena
    /// en forma continua para llegar a 0 en ese momento, sin saltos en la barra de progreso.
    /// </summary>
    public void SyncTimeUntilEnd(float seconds)
    {
        syncedTimeUntilEnd = Mathf.Max(0f, seconds);
    }

    private void Update()
    {
        if (runFinished) return;
        if (!GameManager.Instance.IsGameplayState) return;

        if (runStarted)
        {
            if (syncedTimeUntilEnd.HasValue)
            {
                float target = syncedTimeUntilEnd.Value;
                currentTime = target <= 0.0001f
                    ? 0f
                    : currentTime - Time.deltaTime * (currentTime / target);
            }
            else
            {
                currentTime -= Time.deltaTime;
            }
        }

        if (currentTime <= 0f)
        {
            currentTime = 0f;
            RunManager.Instance.OnRunFinished(); // apaga enemigos y publica la victoria
        }
    }

    private void CallRunEndedEvent(OnRunEndedEvent runEndedEvent)
    {
        EndTrail(runEndedEvent.Result);
    }

    private void EndTrail(RunResult result)
    {
        if (runFinished) return;
        if (result == RunResult.None) return;

        runFinished = true;
        pendingResult = result;
        currentTime = 0f;

        EventBus.Publish(new OnSetTimerStartedEvent(false));

        GameManager.Instance.EnterTransitionState();

        if (cinematicSystem == null)
        {
            Debug.LogError("[SceneRunController] CinematicSystem no asignado. Resuelvo sin cinemática.");
            FinishTrail();
            return;
        }

        cinematicSystem.CinematicPlay(result);
    }

    private void FinishTrail()
    {
        if (pendingResult == RunResult.Defeat)
        {
            GameManager.Instance.Defeat();
            return;
        }

        if (GameManager.Instance.IsFinalStation())
        {
            var sessionConfigRef = ServiceLocator.Get<SessionConfig>();
            string stationName = GameManager.Instance.GetStationNameByLevel(sessionConfigRef.CurrentLevel);
            AnalyticsManager.Instance.RegisterWin(stationName);
            GameManager.Instance.Victory();
        }
        else
        {
            EventBus.Publish(new OnTrailEnd());
            GameManager.Instance.GoToStore();
        }
            
    }

    private void CallSetRunStartedEvent(OnSetTimerStartedEvent startTimerEvent)
    {
        SetRunStarted(startTimerEvent.Can);
    }

    private void SetRunStarted(bool runStarted)
    {
        this.runStarted = runStarted;
    }
}