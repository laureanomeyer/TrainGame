using System;
using System.Threading;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;

public class GoldCollector
{
    private WagonHP wagonHP;

    private PlayerData playerDataRef;

    private float gold;
    public float Gold => gold;

    private float goldLossPerSecond;

    private float storageCapacity;

    private float goldLossAccumulator;

    private TextMeshProUGUI goldDisplayUI;

    private float originalFontSize;
    private float maxFontSize = 16f;

    private float duration = 0.3f;

    private CancellationTokenSource cts;

    private Action<float, float> setCoinsModels;
    private StatSystem statsRef;
    private bool firstGoldEarned = false;

    private float maxGold;

    public GoldCollector(WagonHP hpController, TextMeshProUGUI CurrentGoldUI, float collectorStorageCapacity, Action<float, float> action, float goldLossPerSecond)
    {
        wagonHP = hpController;
        goldDisplayUI = CurrentGoldUI;
        originalFontSize = goldDisplayUI.fontSize;
        storageCapacity = collectorStorageCapacity;
        this.goldLossPerSecond = goldLossPerSecond;
        this.setCoinsModels = action;

        var statsRef = ServiceLocator.Get<StatSystem>();
        maxGold = statsRef.GetLocoMultiplier(StatType.GoldMultiplier);

        statsRef = ServiceLocator.Get<StatSystem>();
        playerDataRef = ServiceLocator.Get<PlayerData>();

        setCoinsModels(gold, storageCapacity);
        EventBus.Subscribe<OnGoldEarnedEvent>(CollectGold);
        EventBus.Subscribe<OnTrailEnd>(SetGoldInPlayerData);
    }

    public void Tick()
    {
        if (wagonHP.CurrentHp <= 0)
        {
            LoseGoldOverTime(Time.deltaTime);
        }
    }

    public void ActivateOnDestroy()
    {
        EventBus.Unsubscribe<OnGoldEarnedEvent>(CollectGold);
        EventBus.Unsubscribe<OnTrailEnd>(SetGoldInPlayerData);
        cts?.Cancel();
        cts?.Dispose();
    }

    public void CollectGold(OnGoldEarnedEvent goldEvent)
    {
        AudioManager.Instance.Play($"SFXCoinGain{UnityEngine.Random.Range(1, 3)}");

        //wagonHP.IsBroken == false
        if (wagonHP.CurrentHp > 0)
        {
            gold += goldEvent.Amount;

            if(gold > maxGold)
            {
                gold = maxGold;
            }

            EventBus.Publish(new OnSetGoldWagonWaypoint(true));

            setCoinsModels(gold, storageCapacity);
            goldDisplayUI.text = "$" + gold;
            PlayScaleEffect();

            if (!firstGoldEarned)
            {
                EventBus.Publish(new OnAdvanceTutorialStep());
                firstGoldEarned = !firstGoldEarned;
            }
        }
        else
        {
            EmptyGold();
        }
    }

    private void LoseGoldOverTime(float deltaTime)
    {
        if (gold <= 0f || goldLossPerSecond <= 0f) return;

        goldLossAccumulator += goldLossPerSecond * deltaTime;

        int wholeLoss = Mathf.FloorToInt(goldLossAccumulator);
        if (wholeLoss <= 0) return;

        goldLossAccumulator -= wholeLoss;
        gold -= wholeLoss;
        setCoinsModels(gold, storageCapacity);
        goldDisplayUI.text = "$" + gold;

        if (gold <= 0f)
        {
            EmptyGold();
            return;
        }
    }

    public void EmptyGold()
    {
        //goldDisplayUI.text = string.Empty;
        EventBus.Publish(new OnSetGoldWagonWaypoint(false));
    }

    private void SetGoldInPlayerData(OnTrailEnd goldEvent)
    {
        playerDataRef.AddPlayerGold(gold);
    }

    private async void PlayScaleEffect()
    {
        cts?.Cancel();
        cts = new CancellationTokenSource();
        var token = cts.Token;
        try
        {
            await AnimateFontSize(originalFontSize, maxFontSize, duration, token);
            await AnimateFontSize(maxFontSize, originalFontSize, duration, token);
        }
        catch (OperationCanceledException) { }
    }

    private async Task AnimateFontSize(float from, float to, float dur, CancellationToken token)
    {
        float elapsed = 0f;

        while (elapsed < dur)
        {
            token.ThrowIfCancellationRequested();

            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / dur);
            t = t * t * (3f - 2f * t);

            goldDisplayUI.fontSize = Mathf.Lerp(from, to, t);

            await Task.Yield();
        }

        goldDisplayUI.fontSize = to;
    }
}
