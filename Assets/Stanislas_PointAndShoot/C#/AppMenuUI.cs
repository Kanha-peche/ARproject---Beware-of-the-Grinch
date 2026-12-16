using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Menu vertical Calage (développeur) / Jeu + message d'état.
/// Le bouton Jeu n'est cliquable (dégrisé) que si un ancres.json avec des ancres existe ; le recalage
/// des ancres se fait ensuite automatiquement pendant le Jeu.
/// </summary>
public class AppMenuUI : MonoBehaviour
{
    [SerializeField] GameManager gameManager;

    [Header("Boutons")]
    [SerializeField] Button calageButton;
    [SerializeField] Button jeuButton;

    [Header("Outils du Calage (visibles seulement pendant le Calage)")]
    [SerializeField] GameObject calageTools;
    [SerializeField] Button validateAnchorButton;
    [SerializeField] Button undoButton;
    [SerializeField] Button restartButton;

    [Header("Debug")]
    [SerializeField] PlaneDebugView planeDebug;
    [SerializeField] Button planeDebugButton;
    [SerializeField] TMP_Text planeDebugLabel;

    [Header("Texte")]
    [SerializeField] TMP_Text statusText;

    [Header("Couleurs")]
    [SerializeField] Color normalColor = Color.white;
    [SerializeField] Color activeColor = new Color(0.55f, 0.85f, 1f);

    void OnEnable()
    {
        if (planeDebug == null)
            planeDebug = FindFirstObjectByType<PlaneDebugView>();
        if (planeDebug != null && planeDebugButton != null)
        {
            planeDebugButton.onClick.AddListener(planeDebug.Toggle);
            planeDebug.VisibilityChanged += OnPlaneDebugChanged;
            OnPlaneDebugChanged(planeDebug.Visible);
        }

        if (gameManager == null)
            gameManager = FindFirstObjectByType<GameManager>();
        if (gameManager == null)
            return;

        if (calageButton != null) calageButton.onClick.AddListener(gameManager.StartCalage);
        if (jeuButton != null) jeuButton.onClick.AddListener(gameManager.StartGame);
        if (validateAnchorButton != null) validateAnchorButton.onClick.AddListener(gameManager.ValidateAnchor);
        if (undoButton != null) undoButton.onClick.AddListener(gameManager.UndoLastAnchor);
        if (restartButton != null) restartButton.onClick.AddListener(gameManager.StartCalage);

        gameManager.PhaseChanged += OnPhaseChanged;
        gameManager.StatusChanged += OnStatusChanged;
        gameManager.GameReadyChanged += OnGameReadyChanged;

        Refresh();
    }

    void OnDisable()
    {
        if (planeDebug != null && planeDebugButton != null)
        {
            planeDebugButton.onClick.RemoveListener(planeDebug.Toggle);
            planeDebug.VisibilityChanged -= OnPlaneDebugChanged;
        }

        if (gameManager == null)
            return;

        if (calageButton != null) calageButton.onClick.RemoveListener(gameManager.StartCalage);
        if (jeuButton != null) jeuButton.onClick.RemoveListener(gameManager.StartGame);
        if (validateAnchorButton != null) validateAnchorButton.onClick.RemoveListener(gameManager.ValidateAnchor);
        if (undoButton != null) undoButton.onClick.RemoveListener(gameManager.UndoLastAnchor);
        if (restartButton != null) restartButton.onClick.RemoveListener(gameManager.StartCalage);

        gameManager.PhaseChanged -= OnPhaseChanged;
        gameManager.StatusChanged -= OnStatusChanged;
        gameManager.GameReadyChanged -= OnGameReadyChanged;
    }

    void Update()
    {
        if (gameManager == null)
            return;

        // Les boutons d'action ne sont cliquables que quand l'action a un sens.
        if (validateAnchorButton != null)
            validateAnchorButton.interactable = gameManager.CanValidateAnchor;
        if (undoButton != null)
            undoButton.interactable = gameManager.CanUndoCalage;
    }

    void OnPlaneDebugChanged(bool visible)
    {
        if (planeDebugLabel != null)
            planeDebugLabel.text = visible ? "Plans : ON" : "Plans : OFF";
        if (planeDebugButton != null && planeDebugButton.targetGraphic != null)
            planeDebugButton.targetGraphic.color = visible ? new Color(1f, 0.92f, 0.2f) : normalColor;
    }

    void OnPhaseChanged(AppPhase _) => Refresh();
    void OnStatusChanged(string text)
    {
        if (statusText != null) statusText.text = text;
    }
    void OnGameReadyChanged(bool _) => Refresh();

    void Refresh()
    {
        if (statusText != null) statusText.text = gameManager.Status;
        if (jeuButton != null)
        {
            // Build limité au Calage : le bouton Jeu est masqué.
            jeuButton.gameObject.SetActive(!gameManager.CalageOnlyBuild);
            jeuButton.interactable = gameManager.GameReady;
        }
        if (calageTools != null)
            calageTools.SetActive(gameManager.Phase == AppPhase.Calage);

        if (calageButton != null) Tint(calageButton, gameManager.Phase == AppPhase.Calage);
        if (jeuButton != null) Tint(jeuButton, gameManager.Phase == AppPhase.Jeu);
    }

    void Tint(Button button, bool active)
    {
        if (button.targetGraphic != null)
            button.targetGraphic.color = active ? activeColor : normalColor;
    }
}
