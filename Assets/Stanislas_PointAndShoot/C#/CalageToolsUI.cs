using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Boutons du Calage (poser de nouvelles ancres) : Calage / Recommencer, Valider l'ancre, Annuler.
/// Construits par code et créés par le GameManager seulement quand « Calage Only Build » est coché
/// et « Auto Start Game » décoché. Dans le build de jeu normal, cette interface n'existe pas.
/// </summary>
public class CalageToolsUI : MonoBehaviour
{
    const float RowHeight = 170f;
    const float BottomMargin = 60f;

    GameManager gameManager;
    Button calageButton;
    Button validateButton;
    Button undoButton;
    TMP_Text calageLabel;

    public static CalageToolsUI Create(GameManager gameManager)
    {
        var go = new GameObject("CalageToolsUI");
        var ui = go.AddComponent<CalageToolsUI>();
        ui.gameManager = gameManager;
        ui.Build();
        return ui;
    }

    void Build()
    {
        // Canvas propre, au-dessus de l'interface existante. L'EventSystem de la scène sert aux clics.
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;

        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080f, 1920f);
        scaler.matchWidthOrHeight = 0.5f;

        gameObject.AddComponent<GraphicRaycaster>();

        // Marge basse = barre de navigation / encoche éventuelle (en unités du canvas).
        float inset = Screen.height > 0 ? Screen.safeArea.y * (1920f / Screen.height) : 0f;

        var row = new GameObject("Boutons", typeof(RectTransform)).GetComponent<RectTransform>();
        row.SetParent(transform, false);
        row.anchorMin = new Vector2(0f, 0f);
        row.anchorMax = new Vector2(1f, 0f);
        row.pivot = new Vector2(0.5f, 0f);
        row.anchoredPosition = new Vector2(0f, BottomMargin + inset);
        row.sizeDelta = new Vector2(0f, RowHeight);

        var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.padding = new RectOffset(30, 30, 0, 0);
        layout.spacing = 20f;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = true;

        calageButton = MakeButton(row, "Calage", out calageLabel);
        validateButton = MakeButton(row, "Valider l'ancre", out _);
        undoButton = MakeButton(row, "Annuler", out _);

        calageButton.onClick.AddListener(gameManager.StartCalage);
        validateButton.onClick.AddListener(gameManager.ValidateAnchor);
        undoButton.onClick.AddListener(gameManager.UndoLastAnchor);

        Refresh();
    }

    static Button MakeButton(Transform parent, string label, out TMP_Text text)
    {
        var go = new GameObject(label, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);

        var image = go.GetComponent<Image>();
        image.color = Color.white;

        var button = go.GetComponent<Button>();
        button.targetGraphic = image;
        var colors = button.colors;
        colors.normalColor = new Color(1f, 1f, 1f, 0.95f);
        colors.highlightedColor = new Color(0.85f, 0.95f, 1f, 1f);
        colors.pressedColor = new Color(0.55f, 0.85f, 1f, 1f);
        colors.disabledColor = new Color(1f, 1f, 1f, 0.35f);
        button.colors = colors;

        var textGo = new GameObject("Texte", typeof(RectTransform), typeof(TextMeshProUGUI));
        textGo.transform.SetParent(go.transform, false);
        var rt = (RectTransform)textGo.transform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(10f, 10f);
        rt.offsetMax = new Vector2(-10f, -10f);

        var tmp = textGo.GetComponent<TextMeshProUGUI>();
        tmp.text = label;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = new Color(0.1f, 0.1f, 0.1f);
        tmp.enableAutoSizing = true;
        tmp.fontSizeMin = 24f;
        tmp.fontSizeMax = 46f;
        tmp.raycastTarget = false;
        text = tmp;
        return button;
    }

    void Update()
    {
        Refresh();
    }

    void Refresh()
    {
        if (gameManager == null)
            return;

        // Les boutons d'action ne sont cliquables que quand l'action a un sens.
        validateButton.interactable = gameManager.CanValidateAnchor;
        undoButton.interactable = gameManager.CanUndoCalage;

        string label = gameManager.Phase == AppPhase.Calage ? "Recommencer" : "Calage";
        if (calageLabel.text != label)
            calageLabel.text = label;
    }
}
