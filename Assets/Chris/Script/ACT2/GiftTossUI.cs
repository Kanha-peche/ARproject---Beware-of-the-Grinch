using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

public class GiftTossUI : MonoBehaviour
{
    [Header("Panels")]
    public GameObject panelTutorial;
    public GameObject hudGameplay;
    public GameObject panelVictory;
    public GameObject panelGameOver;

    [Header("HUD Elements")]
    public TMP_Text scoreText;
    public TMP_Text timerText;
    public Image gaugeFillImage;
    public GameObject hintSwipeArrow;
    public RectTransform feedbackPlusOne;

    [Header("Default Display Values")]
    public int defaultTargetGifts = 5;
    public float defaultDurationSeconds = 180f; // 03:00

    [Header("Timer Warning Colors")]
    public Color normalTimerColor = Color.white;
    public Color warningTimerColor = new Color(1f, 0.85f, 0.2f);
    public Color criticalTimerColor = new Color(1f, 0.25f, 0.25f);
    public float warningThreshold = 30f;
    public float criticalThreshold = 10f;

    [Header("Plus One Popup Animation")]
    public float plusOneDuration = 0.7f;
    public float plusOneRisePixels = 80f;

    [Header("Auto Panel Switching on Button Click")]
    [Tooltip("If enabled, clicking JOUER or RÉESSAYER switches straight to HUD_Gameplay automatically.")]
    public bool autoShowHudOnPlayOrRetry = true;

    [Header("Demarrage")]
    [Tooltip("Decoche : aucun menu au demarrage, le tutoriel est affiche par BagAnchor quand le sac est place.")]
    public bool showTutorialOnStart = true;

    [Header("Optional Built-In Timer")]
    public bool runInternalTimer = true;
    private bool internalTimerRunning;
    private float internalTimeRemaining;

    [Header("Events for Gameplay Script (Inspector or Code)")]
    public UnityEvent onPlayClicked;
    public UnityEvent onRetryClicked;
    public UnityEvent onContinueClicked;
    public UnityEvent onCloseClicked;

    // Optional C# events if your teammate prefers subscribing in code
    public event Action PlayRequested;
    public event Action RetryRequested;
    public event Action ContinueRequested;
    public event Action CloseRequested;
    public event Action TimeUp; // le chrono interne arrive a zero

    private Vector2 plusOneStartPos;
    private Coroutine plusOneCoroutine;

    void Awake()
    {
        if (feedbackPlusOne != null)
        {
            plusOneStartPos = feedbackPlusOne.anchoredPosition;
            feedbackPlusOne.gameObject.SetActive(false);
        }
    }

    void Start()
    {
        if (showTutorialOnStart) ShowTutorial(); else HideAllPanels();
        ResetHUD(defaultTargetGifts, defaultDurationSeconds);
    }

    void Update()
    {
        if (!runInternalTimer || !internalTimerRunning) return;

        internalTimeRemaining -= Time.deltaTime;
        if (internalTimeRemaining <= 0f)
        {
            internalTimeRemaining = 0f;
            internalTimerRunning = false;
            SetTimer(0f);
            TimeUp?.Invoke();
            ShowGameOver();
            return;
        }

        SetTimer(internalTimeRemaining);
    }

    // ========================
    // PANEL STATES
    // ========================

    public void ShowTutorial()
    {
        SetPanels(tutorial: true, hud: false, victory: false, gameOver: false);
    }

    public void ShowGameplay()
    {
        SetPanels(tutorial: false, hud: true, victory: false, gameOver: false);
    }

    public void ShowVictory()
    {
        StopPlusOnePopup();
        SetPanels(tutorial: false, hud: false, victory: true, gameOver: false);
    }

    public void ShowGameOver()
    {
        StopPlusOnePopup();
        SetPanels(tutorial: false, hud: false, victory: false, gameOver: true);
    }

    public void HideAllPanels()
    {
        StopPlusOnePopup();
        SetPanels(tutorial: false, hud: false, victory: false, gameOver: false);
    }

    // ========================
    // HUD UPDATES (CALL FROM GAMEPLAY SCRIPT)
    // ========================

    public void ResetHUD(int targetGifts, float durationSeconds)
    {
        SetScore(0, targetGifts);
        SetTimer(durationSeconds);
        SetGaugeFill(0f);
        SetSwipeHintVisible(true);
        StopPlusOnePopup();
    }

    public void SetScore(int currentGifts, int targetGifts)
    {
        if (scoreText != null)
            scoreText.text = $"{currentGifts}/{targetGifts}";
    }

    public void SetTimer(float secondsRemaining)
    {
        if (timerText == null) return;

        float clamped = Mathf.Max(0f, secondsRemaining);
        int minutes = Mathf.FloorToInt(clamped / 60f);
        int seconds = Mathf.FloorToInt(clamped % 60f);
        timerText.text = $"{minutes:00}:{seconds:00}";

        if (clamped <= criticalThreshold && clamped > 0f)
        {
            float pulse = Mathf.PingPong(Time.time * 6f, 1f);
            timerText.color = Color.Lerp(criticalTimerColor, normalTimerColor, pulse);
        }
        else if (clamped <= warningThreshold)
        {
            timerText.color = warningTimerColor;
        }
        else
        {
            timerText.color = normalTimerColor;
        }
    }

    /// <summary>
    /// Sets the vertical right-hand gauge fill between 0 (empty) and 1 (full).
    /// Works for either throw power or gift progress.
    /// </summary>
    public void SetGaugeFill(float normalizedValue)
    {
        if (gaugeFillImage != null)
            gaugeFillImage.fillAmount = Mathf.Clamp01(normalizedValue);
    }

    public void SetSwipeHintVisible(bool visible)
    {
        if (hintSwipeArrow != null)
            hintSwipeArrow.SetActive(visible);
    }

    public void PlayPlusOnePopup()
    {
        if (feedbackPlusOne == null || !gameObject.activeInHierarchy) return;

        if (plusOneCoroutine != null)
            StopCoroutine(plusOneCoroutine);

        plusOneCoroutine = StartCoroutine(PlusOneRoutine());
    }

    // ========================
    // BUTTON HOOKS (WIRE IN INSPECTOR OnClick)
    // ========================

    public void OnPlayButtonPressed()
    {
        if (autoShowHudOnPlayOrRetry)
            ShowGameplay();

        if (runInternalTimer)
        {
            internalTimeRemaining = defaultDurationSeconds;
            internalTimerRunning = true;
            SetTimer(internalTimeRemaining);
        }

        onPlayClicked?.Invoke();
        PlayRequested?.Invoke();
    }

    public void OnRetryButtonPressed()
    {
        if (autoShowHudOnPlayOrRetry)
        {
            ResetHUD(defaultTargetGifts, defaultDurationSeconds);
            ShowGameplay();
        }

        if (runInternalTimer)
        {
            internalTimeRemaining = defaultDurationSeconds;
            internalTimerRunning = true;
            SetTimer(internalTimeRemaining);
        }

        onRetryClicked?.Invoke();
        RetryRequested?.Invoke();
    }

    public void OnContinueButtonPressed()
    {
        HideAllPanels();
        onContinueClicked?.Invoke();
        ContinueRequested?.Invoke();
    }

    public void OnCloseButtonPressed()
    {
        HideAllPanels();
        onCloseClicked?.Invoke();
        CloseRequested?.Invoke();
    }

    // ========================
    // INTERNAL HELPERS
    // ========================

    private void SetPanels(bool tutorial, bool hud, bool victory, bool gameOver)
    {
        if (!hud) internalTimerRunning = false;
        if (panelTutorial != null) panelTutorial.SetActive(tutorial);
        if (hudGameplay != null) hudGameplay.SetActive(hud);
        if (panelVictory != null) panelVictory.SetActive(victory);
        if (panelGameOver != null) panelGameOver.SetActive(gameOver);
    }

    private void StopPlusOnePopup()
    {
        if (plusOneCoroutine != null)
        {
            StopCoroutine(plusOneCoroutine);
            plusOneCoroutine = null;
        }

        if (feedbackPlusOne != null)
        {
            feedbackPlusOne.gameObject.SetActive(false);
            feedbackPlusOne.anchoredPosition = plusOneStartPos;
        }
    }

    private IEnumerator PlusOneRoutine()
    {
        feedbackPlusOne.anchoredPosition = plusOneStartPos;
        feedbackPlusOne.gameObject.SetActive(true);

        float elapsed = 0f;
        while (elapsed < plusOneDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / plusOneDuration);
            feedbackPlusOne.anchoredPosition = plusOneStartPos + Vector2.up * (plusOneRisePixels * t);
            yield return null;
        }

        feedbackPlusOne.gameObject.SetActive(false);
        feedbackPlusOne.anchoredPosition = plusOneStartPos;
        plusOneCoroutine = null;
    }

    // ========================
    // PLAY MODE TEST SHORTCUTS (Right-click component header in Inspector)
    // ========================

    [ContextMenu("Test / Show Tutorial")]
    private void TestShowTutorial() => ShowTutorial();

    [ContextMenu("Test / Show Gameplay + 50% Gauge")]
    private void TestShowGameplay()
    {
        ShowGameplay();
        SetScore(2, defaultTargetGifts);
        SetTimer(25f);
        SetGaugeFill(0.5f);
    }

    [ContextMenu("Test / Trigger +1! Popup")]
    private void TestPlusOne() => PlayPlusOnePopup();

    [ContextMenu("Test / Show Victory")]
    private void TestShowVictory() => ShowVictory();

    [ContextMenu("Test / Show Game Over")]
    private void TestShowGameOver() => ShowGameOver();
}