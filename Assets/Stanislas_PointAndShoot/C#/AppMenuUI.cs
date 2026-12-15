using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Menu vertical Calage / Recalage / Jeu + message d'état.
/// Le bouton Jeu n'est cliquable (dégrisé) que lorsque les 4 ancres sont récupérées.
/// </summary>
public class AppMenuUI : MonoBehaviour
{
    [SerializeField] GameManager gameManager;

    [Header("Boutons")]
    [SerializeField] Button calageButton;
    [SerializeField] Button recalageButton;
    [SerializeField] Button jeuButton;

    [Header("Texte")]
    [SerializeField] TMP_Text statusText;

    [Header("Couleurs")]
    [SerializeField] Color normalColor = Color.white;
    [SerializeField] Color activeColor = new Color(0.55f, 0.85f, 1f);

    void OnEnable()
    {
        if (gameManager == null)
            gameManager = FindFirstObjectByType<GameManager>();
        if (gameManager == null)
            return;

        calageButton.onClick.AddListener(gameManager.StartCalage);
        recalageButton.onClick.AddListener(gameManager.StartRecalage);
        jeuButton.onClick.AddListener(gameManager.StartGame);

        gameManager.PhaseChanged += OnPhaseChanged;
        gameManager.StatusChanged += OnStatusChanged;
        gameManager.GameReadyChanged += OnGameReadyChanged;

        Refresh();
    }

    void OnDisable()
    {
        if (gameManager == null)
            return;

        calageButton.onClick.RemoveListener(gameManager.StartCalage);
        recalageButton.onClick.RemoveListener(gameManager.StartRecalage);
        jeuButton.onClick.RemoveListener(gameManager.StartGame);

        gameManager.PhaseChanged -= OnPhaseChanged;
        gameManager.StatusChanged -= OnStatusChanged;
        gameManager.GameReadyChanged -= OnGameReadyChanged;
    }

    void OnPhaseChanged(AppPhase _) => Refresh();
    void OnStatusChanged(string text) => statusText.text = text;
    void OnGameReadyChanged(bool _) => Refresh();

    void Refresh()
    {
        statusText.text = gameManager.Status;
        jeuButton.interactable = gameManager.GameReady;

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
