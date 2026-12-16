using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Menu vertical Calage / Recalage / Jeu + message d'état.
/// Le bouton Jeu n'est cliquable (dégrisé) que lorsque les ancres sont récupérées et validées.
/// </summary>
public class AppMenuUI : MonoBehaviour
{
    [SerializeField] GameManager gameManager;

    [Header("Boutons")]
    [SerializeField] Button calageButton;
    [SerializeField] Button recalageButton;
    [SerializeField] Button jeuButton;

    [Header("Outils du Calage (visibles seulement pendant le Calage)")]
    [SerializeField] GameObject calageTools;
    [SerializeField] Button validateAnchorButton;
    [SerializeField] Button undoButton;
    [SerializeField] Button restartButton;

    [Header("Outils du Recalage (visibles seulement pendant le Recalage)")]
    [SerializeField] GameObject recalageTools;
    [SerializeField] Button validatePlacementButton;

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

        calageButton.onClick.AddListener(gameManager.StartCalage);
        recalageButton.onClick.AddListener(gameManager.StartRecalage);
        jeuButton.onClick.AddListener(gameManager.StartGame);
        if (validateAnchorButton != null) validateAnchorButton.onClick.AddListener(gameManager.ValidateAnchor);
        if (undoButton != null) undoButton.onClick.AddListener(gameManager.UndoLastAnchor);
        if (restartButton != null) restartButton.onClick.AddListener(gameManager.StartCalage);
        if (validatePlacementButton != null) validatePlacementButton.onClick.AddListener(gameManager.ValidatePlacement);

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

        calageButton.onClick.RemoveListener(gameManager.StartCalage);
        recalageButton.onClick.RemoveListener(gameManager.StartRecalage);
        jeuButton.onClick.RemoveListener(gameManager.StartGame);
        if (validateAnchorButton != null) validateAnchorButton.onClick.RemoveListener(gameManager.ValidateAnchor);
        if (undoButton != null) undoButton.onClick.RemoveListener(gameManager.UndoLastAnchor);
        if (restartButton != null) restartButton.onClick.RemoveListener(gameManager.StartCalage);
        if (validatePlacementButton != null) validatePlacementButton.onClick.RemoveListener(gameManager.ValidatePlacement);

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
        if (validatePlacementButton != null)
            validatePlacementButton.interactable = gameManager.CanValidatePlacement;
    }

    void OnPlaneDebugChanged(bool visible)
    {
        if (planeDebugLabel != null)
            planeDebugLabel.text = visible ? "Plans : ON" : "Plans : OFF";
        if (planeDebugButton != null && planeDebugButton.targetGraphic != null)
            planeDebugButton.targetGraphic.color = visible ? new Color(1f, 0.92f, 0.2f) : normalColor;
    }

    void OnPhaseChanged(AppPhase _) => Refresh();
    void OnStatusChanged(string text) => statusText.text = text;
    void OnGameReadyChanged(bool _) => Refresh();

    void Refresh()
    {
        statusText.text = gameManager.Status;
        jeuButton.interactable = gameManager.GameReady;
        if (calageTools != null)
            calageTools.SetActive(gameManager.Phase == AppPhase.Calage);
        if (recalageTools != null)
            recalageTools.SetActive(gameManager.Phase == AppPhase.Recalage);

        Tint(calageButton, gameManager.Phase == AppPhase.Calage);
        Tint(recalageButton, gameManager.Phase == AppPhase.Recalage);
        Tint(jeuButton, gameManager.Phase == AppPhase.Jeu);
    }

    void Tint(Button button, bool active)
    {
        if (button.targetGraphic != null)
            button.targetGraphic.color = active ? activeColor : normalColor;
    }
}
