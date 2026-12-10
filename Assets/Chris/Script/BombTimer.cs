using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using TMPro;

public class BombTimer : MonoBehaviour
{
    [Header("Timer Settings")]
    public float startTimeSeconds = 180f; // 3 minutes
    public float wrongCodePenalty = 15f;  // Time lost on decoy/wrong code

    [Header("UI References")]
    public TMP_Text timerText;            // Drag a new TMP_Text inside HUD_Objectives
    public GameObject panelGameOver;      // Drag your Game Over popup panel
    public GameObject panelKeypad;
    public GameObject panelWires;

    [Header("Optional Explosion VFX")]
    public ParticleSystem explosionVFX;   // Optional burst particle on 00:00
    public float gameOverPopupDelay = 1.2f;

    [Header("Reset & Game Over Events")]
    public UnityEvent onTimeExpired;      // Optional: stop ticking on game over
    public UnityEvent onRestartGame;      // Hook BombController.ResetBomb & WireMiniGameUI.ResetWires here

    private float timeRemaining;
    private bool isRunning = true;

    void Start()
    {
        timeRemaining = startTimeSeconds;
        isRunning = true;

        if (panelGameOver != null)
            panelGameOver.SetActive(false);

        UpdateTimerDisplay();
    }

    void Update()
    {
        if (!isRunning) return;

        timeRemaining -= Time.deltaTime;

        if (timeRemaining <= 0f)
        {
            timeRemaining = 0f;
            TriggerGameOver();
        }

        UpdateTimerDisplay();
    }

    // Hook this to BombController -> OnBombDefused() in the Inspector
    public void StopTimer()
    {
        isRunning = false;
        if (timerText != null)
            timerText.color = Color.green;
    }

    // Call this from KeypadUI when a wrong/decoy code is entered
    public void ApplyWrongCodePenalty()
    {
        if (!isRunning) return;

        timeRemaining = Mathf.Max(0f, timeRemaining - wrongCodePenalty);
        UpdateTimerDisplay();

        if (timeRemaining <= 0f)
            TriggerGameOver();
    }

    // Hook this to the "Réessayer" Button on Panel_GameOver
    public void RestartMiniGame()
    {
        StopAllCoroutines();
        timeRemaining = startTimeSeconds;
        isRunning = true;

        if (explosionVFX != null)
            explosionVFX.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        if (panelGameOver != null)
            panelGameOver.SetActive(false);

        UpdateTimerDisplay();
        onRestartGame?.Invoke();
    }

    private void TriggerGameOver()
    {
        isRunning = false;

        if (panelKeypad != null) panelKeypad.SetActive(false);
        if (panelWires != null) panelWires.SetActive(false);

        if (explosionVFX != null)
        {
            explosionVFX.gameObject.SetActive(true);
            explosionVFX.Play(true); // Plays both Explosion01_Mobile and Subexplosion
        }

        onTimeExpired?.Invoke();
        StartCoroutine(ShowGameOverDelayed());
        Debug.Log("BOUM ! Temps écoulé.");
    }

    private IEnumerator ShowGameOverDelayed()
    {
        yield return new WaitForSeconds(gameOverPopupDelay);

        if (panelGameOver != null)
            panelGameOver.SetActive(true);
    }

    private void UpdateTimerDisplay()
    {
        if (timerText == null) return;

        int minutes = Mathf.FloorToInt(timeRemaining / 60f);
        int seconds = Mathf.FloorToInt(timeRemaining % 60f);
        timerText.text = $"{minutes:00}:{seconds:00}";

        if (!isRunning && timeRemaining > 0f) return; // Keep green on victory

        if (timeRemaining <= 30f)
        {
            // Flash red during the last 30 seconds
            float flash = Mathf.PingPong(Time.time * 4f, 1f);
            timerText.color = Color.Lerp(Color.white, Color.red, flash);
        }
        else if (timeRemaining <= 60f)
        {
            timerText.color = Color.yellow;
        }
        else
        {
            timerText.color = Color.white;
        }
    }
}