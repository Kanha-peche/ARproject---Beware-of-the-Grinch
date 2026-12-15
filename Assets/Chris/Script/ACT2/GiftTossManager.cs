using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

public class GiftTossManager : MonoBehaviour
{
    public enum GaugeMode
    {
        ThrowPower,
        SackProgress
    }

    [Header("Gameplay Settings")]
    public int targetGifts = 5;
    public float durationSeconds = 180f; // 03:00
    public GaugeMode gaugeMode = GaugeMode.ThrowPower;

    [Header("Panels")]
    public GameObject panelTutorial;
    public GameObject hudGameplay;
    public GameObject panelVictory;
    public GameObject panelGameOver;

    [Header("HUD References")]
    public TMP_Text scoreText;
    public TMP_Text timerText;
    public Image gaugeFillImage;
    public GameObject hintSwipeArrow;
    public RectTransform feedbackPlusOne;

    [Header("Timer Warning Colors")]
    public Color normalTimerColor = Color.white;
    public Color warningTimerColor = new Color(1f, 0.85f, 0.2f);
    public Color criticalTimerColor = new Color(1f, 0.25f, 0.25f);
    public float warningThreshold = 30f;
    public float criticalThreshold = 10f;

    [Header("Plus One Popup Animation")]
    public float plusOneDuration = 0.7f;
    public float plusOneRisePixels = 80f;

    [Header("Scene References")]
    public GiftThrowController throwController;
    public SackGoalTrigger sackTrigger;

    [Header("Integration Events")]
    public UnityEvent onMiniGameWon;

    public bool IsPlaying { get; private set; }

    private int savedGifts;
    private float timeRemaining;
    private bool hasThrownOnce;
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
        ShowTutorialState();
    }

    void Update()
    {
        if (!IsPlaying) return;

        timeRemaining -= Time.deltaTime;
        if (timeRemaining <= 0f)
        {
            timeRemaining = 0f;
            UpdateTimerUI();
            TriggerGameOver();
            return;
        }

        UpdateTimerUI();
    }

    public void ShowTutorialState()
    {
        IsPlaying = false;
        savedGifts = 0;
        timeRemaining = durationSeconds;
        hasThrownOnce = false;

        SetPanelState(tutorial: true, hud: false, victory: false, gameOver: false);

        if (throwController != null) throwController.ClearAllGifts();
        if (sackTrigger != null) sackTrigger.ResetScoredList();

        UpdateScoreUI();
        UpdateTimerUI();
        SetGaugeFill(0f);
    }

    // Wire this to the green JOUER button on Panel_Tutorial
    public void StartGame()
    {
        savedGifts = 0;
        timeRemaining = durationSeconds;
        hasThrownOnce = false;
        IsPlaying = true;

        SetPanelState(tutorial: false, hud: true, victory: false, gameOver: false);

        if (hintSwipeArrow != null) hintSwipeArrow.SetActive(true);
        if (feedbackPlusOne != null) feedbackPlusOne.gameObject.SetActive(false);

        if (sackTrigger != null) sackTrigger.ResetScoredList();
        if (throwController != null)
        {
            throwController.ClearAllGifts();
            throwController.SpawnNextGiftNow();
        }

        UpdateScoreUI();
        UpdateTimerUI();
        SetGaugeFill(0f);
    }

    // Wire this to the red RÉESSAYER button on Panel_GameOver (and Victory if kept)
    public void RetryGame()
    {
        StartGame();
    }

    // Wire this to the green CONTINUER button on Panel_Victory
    public void ContinueAfterWin()
    {
        SetPanelState(tutorial: false, hud: false, victory: false, gameOver: false);
        onMiniGameWon?.Invoke();
    }

    public void NotifyFirstThrow()
    {
        if (hasThrownOnce) return;
        hasThrownOnce = true;

        if (hintSwipeArrow != null)
            hintSwipeArrow.SetActive(false);
    }

    public void SetThrowPowerGauge(float normalizedPower)
    {
        if (gaugeMode == GaugeMode.ThrowPower)
            SetGaugeFill(normalizedPower);
    }

    public void RegisterGiftSaved()
    {
        if (!IsPlaying) return;

        savedGifts = Mathf.Min(savedGifts + 1, targetGifts);
        UpdateScoreUI();

        if (gaugeMode == GaugeMode.SackProgress)
            SetGaugeFill((float)savedGifts / targetGifts);

        if (feedbackPlusOne != null)
        {
            if (plusOneCoroutine != null) StopCoroutine(plusOneCoroutine);
            plusOneCoroutine = StartCoroutine(PlayPlusOneCoroutine());
        }

        if (savedGifts >= targetGifts)
            TriggerVictory();
    }

    private void TriggerVictory()
    {
        IsPlaying = false;
        if (throwController != null) throwController.ClearAllGifts();
        SetPanelState(tutorial: false, hud: false, victory: true, gameOver: false);
    }

    private void TriggerGameOver()
    {
        IsPlaying = false;
        if (throwController != null) throwController.ClearAllGifts();
        SetPanelState(tutorial: false, hud: false, victory: false, gameOver: true);
    }

    private void SetPanelState(bool tutorial, bool hud, bool victory, bool gameOver)
    {
        if (panelTutorial != null) panelTutorial.SetActive(tutorial);
        if (hudGameplay != null) hudGameplay.SetActive(hud);
        if (panelVictory != null) panelVictory.SetActive(victory);
        if (panelGameOver != null) panelGameOver.SetActive(gameOver);
    }

    private void UpdateScoreUI()
    {
        if (scoreText != null)
            scoreText.text = $"{savedGifts}/{targetGifts}";
    }

    private void UpdateTimerUI()
    {
        if (timerText == null) return;

        int minutes = Mathf.FloorToInt(timeRemaining / 60f);
        int seconds = Mathf.FloorToInt(timeRemaining % 60f);
        timerText.text = $"{minutes:00}:{seconds:00}";

        if (timeRemaining <= criticalThreshold)
        {
            float pulse = Mathf.PingPong(Time.time * 6f, 1f);
            timerText.color = Color.Lerp(criticalTimerColor, normalTimerColor, pulse);
        }
        else if (timeRemaining <= warningThreshold)
        {
            timerText.color = warningTimerColor;
        }
        else
        {
            timerText.color = normalTimerColor;
        }
    }

    private void SetGaugeFill(float amount)
    {
        if (gaugeFillImage != null)
            gaugeFillImage.fillAmount = Mathf.Clamp01(amount);
    }

    private IEnumerator PlayPlusOneCoroutine()
    {
        feedbackPlusOne.anchoredPosition = plusOneStartPos;
        feedbackPlusOne.gameObject.SetActive(true);

        float elapsed = 0f;
        while (elapsed < plusOneDuration)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / plusOneDuration;
            feedbackPlusOne.anchoredPosition = plusOneStartPos + Vector2.up * (plusOneRisePixels * t);
            yield return null;
        }

        feedbackPlusOne.gameObject.SetActive(false);
        feedbackPlusOne.anchoredPosition = plusOneStartPos;
        plusOneCoroutine = null;
    }
}