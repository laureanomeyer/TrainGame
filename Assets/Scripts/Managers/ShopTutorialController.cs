using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Events;

public class ShopTutorialController : MonoBehaviour
{
    private string CompletedKey = "ShopTutorialCompleted";

    [Serializable]
    private class ShopStep
    {
        [TextArea(2, 5)] public string text;
        [Tooltip("Zona que queda iluminada. Vacio = oscurece toda la pantalla y muestra el texto.")]
        public RectTransform highlight;
    }

    [SerializeField] private ShopStep[] steps;

    [Header("Oscurecido")]
    [SerializeField] private CanvasGroup overlay;
    [SerializeField] private RectTransform top;
    [SerializeField] private RectTransform bottom;
    [SerializeField] private RectTransform left;
    [SerializeField] private RectTransform right;

    [Header("Player")]
    [SerializeField] private PlayerBrain player;
    [SerializeField] private CursorType cursorAfterTutorial = CursorType.Gameplay;

    private int currentStep;
    private bool running;
    private bool acceptingInput;
    private bool textRevealing;
    private bool couldAttack;

    private void Awake()
    {
        SetOverlayVisible(false);

        EventBus.Subscribe<OnAdvanceTutorialStepByClick>(AdvanceStepByClicking);
        EventBus.Subscribe<OnSkipTutorial>(SkipTutorial);
        EventBus.Subscribe<OnTutorialTextRevealStateEvent>(SetTextRevealing);
    }

    private void OnDestroy()
    {
        EventBus.Unsubscribe<OnAdvanceTutorialStepByClick>(AdvanceStepByClicking);
        EventBus.Unsubscribe<OnSkipTutorial>(SkipTutorial);
        EventBus.Unsubscribe<OnTutorialTextRevealStateEvent>(SetTextRevealing);
    }

    /// <summary>Llamar cuando el jugador termino de elegir las mejoras.</summary>
    public void StartTutorial()
    {
        if (running || steps.Length == 0) return;
        if (PlayerPrefs.GetInt(CompletedKey, 0) == 1) return;

        running = true;
        StartCoroutine(Begin());
    }

    private IEnumerator Begin()
    {
        yield return null;

        couldAttack = player.CanAttack;

        EventBus.Publish(new OnFreezePlayerEvent(false));
        EventBus.Publish(new OnSetAttackEnabledEvent(false));
        EventBus.Publish(new OnShowCursorEvent(CursorType.HiddenAndFrozen));

        SetOverlayVisible(true);
        EventBus.Publish(new OnSetTutorialVisibleEvent(true));

        EnterStep(0);
        acceptingInput = true;
    }

    private void AdvanceStepByClicking(OnAdvanceTutorialStepByClick ev)
    {
        if (!acceptingInput) return;
        if (PauseMenuManager.Instance.IsPaused) return;

        if (textRevealing)
        {
            EventBus.Publish(new OnCompleteTutorialTextEvent());
            return;
        }

        if (currentStep + 1 < steps.Length) EnterStep(currentStep + 1);
        else StartCoroutine(Finish());
    }

    private void SkipTutorial(OnSkipTutorial ev)
    {
        if (!acceptingInput) return;
        if (PauseMenuManager.Instance.IsPaused) return;

        StartCoroutine(Finish());
    }

    private void SetTextRevealing(OnTutorialTextRevealStateEvent ev) => textRevealing = ev.Revealing;

    private void EnterStep(int index)
    {
        currentStep = index;
        ShopStep step = steps[index];

        Highlight(step.highlight);
        EventBus.Publish(new OnSetTutorialTextEvent(step.text));
    }

    private IEnumerator Finish()
    {
        acceptingInput = false;

        SetOverlayVisible(false);
        EventBus.Publish(new OnSetTutorialVisibleEvent(false));

        PlayerPrefs.SetInt(CompletedKey, 1);
        PlayerPrefs.Save();


        yield return null;

        EventBus.Publish(new OnFreezePlayerEvent(true));
        EventBus.Publish(new OnSetAttackEnabledEvent(couldAttack));
        EventBus.Publish(new OnShowCursorEvent(cursorAfterTutorial));

        running = false;
    }

    private void SetOverlayVisible(bool visible)
    {
        overlay.alpha = visible ? 1f : 0f;
        overlay.blocksRaycasts = visible;
    }

    private void Highlight(RectTransform target)
    {
        // Sin zona: estos valores hacen que Bottom ocupe toda la pantalla
        // y que los otros tres paneles queden sin tamaño.
        Vector2 min = new Vector2(0f, 1f);
        Vector2 max = new Vector2(0f, 1f);

        if (target != null)
        {
            Canvas.ForceUpdateCanvases();

            RectTransform area = (RectTransform)overlay.transform;
            var corners = new Vector3[4];
            target.GetWorldCorners(corners);
            min = ToAnchor(area, target, corners[0]);
            max = ToAnchor(area, target, corners[2]);
        }

        SetAnchors(top, new Vector2(0f, max.y), Vector2.one);
        SetAnchors(bottom, Vector2.zero, new Vector2(1f, min.y));
        SetAnchors(left, new Vector2(0f, min.y), new Vector2(min.x, max.y));
        SetAnchors(right, new Vector2(max.x, min.y), new Vector2(1f, max.y));
    }

    private static Vector2 ToAnchor(RectTransform area, RectTransform target, Vector3 worldPoint)
    {
        Vector2 screen = RectTransformUtility.WorldToScreenPoint(CameraOf(target), worldPoint);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(area, screen, CameraOf(area), out Vector2 local);
        return Rect.PointToNormalized(area.rect, local);
    }

    private static Camera CameraOf(RectTransform rect)
    {
        Canvas canvas = rect.GetComponentInParent<Canvas>().rootCanvas;
        return canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
    }

    private static void SetAnchors(RectTransform panel, Vector2 min, Vector2 max)
    {
        panel.anchorMin = min;
        panel.anchorMax = max;
        panel.offsetMin = Vector2.zero;
        panel.offsetMax = Vector2.zero;
    }

    [ContextMenu("Resetear tutorial de tienda")]
    private void ResetTutorial() => PlayerPrefs.DeleteKey(CompletedKey);
}