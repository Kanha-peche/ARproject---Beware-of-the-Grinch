using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Events;

public class Act1UI : MonoBehaviour
{
    [Header("Panels")]
    public GameObject panelTutorial;
    public GameObject hudGameplay;
    public GameObject panelVictory;

    [Header("HUD Elements")]
    public TMP_Text scoreText;
    public RectTransform feedbackPlusOne;

    [Header("Plus One Settings")]
    public float plusOneDuration = 0.65f;
    public float plusOneRisePixels = 75f;

    [Header("Events")]
    public UnityEvent onPlayClicked;
    public UnityEvent onContinueClicked;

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

    public void ShowTutorial() => SetPanels(tutorial: true, hud: false, victory: false);
    public void ShowGameplay() => SetPanels(tutorial: false, hud: true, victory: false);
    public void ShowVictory() => SetPanels(tutorial: false, hud: false, victory: true);

    public void UpdateScore(int current, int target)
    {
        if (scoreText != null)
            scoreText.text = $"{current}/{target}";
    }

    public void PlayPlusOnePopup()
    {
        if (feedbackPlusOne == null) return;
        if (plusOneCoroutine != null) StopCoroutine(plusOneCoroutine);
        plusOneCoroutine = StartCoroutine(PlusOneRoutine());
    }

    private void SetPanels(bool tutorial, bool hud, bool victory)
    {
        if (panelTutorial != null) panelTutorial.SetActive(tutorial);
        if (hudGameplay != null) hudGameplay.SetActive(hud);
        if (panelVictory != null) panelVictory.SetActive(victory);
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
        plusOneCoroutine = null;
    }

    // Button clicks
    public void OnPlayButtonPressed() => onPlayClicked?.Invoke();
    public void OnContinueButtonPressed() => onContinueClicked?.Invoke();
}