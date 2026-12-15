using System;
using System.Collections;
using System.Collections.Generic;
using Google.XR.ARCoreExtensions;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

public enum AppPhase { Menu, Calage, Recalage, Jeu }

/// <summary>
/// Chef d'orchestre des 3 phases :
///
///  1. Calage   : l'utilisateur place les 4 ancres (touche l'écran sur un plan détecté).
///                Chaque ancre est hébergée chez Google (Cloud Anchor) et son ID est écrit
///                dans cloud_anchors.json (voir AnchorStore).
///  2. Recalage : le JSON est relu, les 4 ancres sont résolues depuis le cloud, et une sphère
///                s'affiche à l'endroit exact de chacune pour vérification.
///  3. Jeu      : accessible seulement quand les 4 ancres sont récupérées ; les 4 spawns
///                (empty GameObjects) sont alors activés sur leurs ancres.
///
/// Pré-requis scène : XR Origin + ARSession + ARAnchorManager + ARRaycastManager + ARPlaneManager
/// + ARCoreExtensions (config avec Cloud Anchor Mode = Enabled).
/// La clé d'API se règle dans Project Settings > XR Plug-in Management > ARCore Extensions.
/// </summary>
public class GameManager : MonoBehaviour
{
    [Serializable]
    public class AnchorSlot
    {
        [Tooltip("Nom de l'activité (logs / UI / correspondance avec le JSON).")]
        public string label;

        [Tooltip("Cloud Anchor ID. Rempli automatiquement depuis cloud_anchors.json.")]
        public string cloudAnchorId;

        [Tooltip("Empty GameObject servant de spawn à l'activité. Inactif tant qu'on n'est pas en phase Jeu.")]
        public Transform spawnPoint;

        [Tooltip("Décalage local par rapport à l'ancre (le spawn et la sphère le respectent).")]
        public Vector3 localPositionOffset;
        public Vector3 localEulerOffset;

        [Tooltip("Appelé quand l'ancre est résolue (phase Recalage).")]
        public UnityEvent<Transform> onResolved;

        [NonSerialized] public ARAnchor localAnchor;
        [NonSerialized] public ARCloudAnchor anchor;
        [NonSerialized] public ResolveCloudAnchorPromise promise;
        [NonSerialized] public GameObject marker;
        [NonSerialized] public Transform originalParent;
        [NonSerialized] public Vector3 originalLocalPos;
        [NonSerialized] public Quaternion originalLocalRot;
        [NonSerialized] public bool parentSaved;
        [NonSerialized] public bool resolved;
    }

    [Header("Références AR (auto-détectées si vides)")]
    [SerializeField] ARAnchorManager anchorManager;
    [SerializeField] ARRaycastManager raycastManager;

    [Header("Ancres / activités")]
    [SerializeField]
    List<AnchorSlot> anchors = new List<AnchorSlot>
    {
        new AnchorSlot { label = "Point and Shoot" },
        new AnchorSlot { label = "Lancer de cadeaux (hotte)" },
        new AnchorSlot { label = "Désamorçage bombe du Grinch" },
        new AnchorSlot { label = "Clé (récompense)" },
    };

    [Header("Calage (hébergement)")]
    [Tooltip("Durée de vie des ancres. Maximum 1 avec une clé d'API, 365 avec l'authentification Keyless.")]
    [SerializeField, Range(1, 365)] int ttlDays = 1;
    [Tooltip("Qualité minimale de la zone filmée avant d'accepter de poser une ancre.")]
    [SerializeField] FeatureMapQuality minQuality = FeatureMapQuality.Sufficient;

    [Header("Recalage (résolution)")]
    [SerializeField] int maxRetries = 3;
    [SerializeField] float retryDelaySeconds = 3f;

    [Header("Sphères de contrôle")]
    [Tooltip("Matériau des sphères (URP/Lit ou Unlit). Une couleur différente est appliquée par ancre.")]
    [SerializeField] Material markerMaterial;
    [SerializeField] float markerDiameter = 0.15f;

    [Header("Jeu")]
    [Tooltip("Masque le spawn si ARCore perd complètement l'ancre.")]
    [SerializeField] bool hideWhenTrackingLost = false;

    [Header("Debug")]
    [Tooltip("Dans l'éditeur (pas d'ARCore) : le Recalage réussit immédiatement avec les spawns tels quels.")]
    [SerializeField] bool simulateInEditor = true;

    [Header("Événements")]
    public UnityEvent<string, Transform> onAnchorResolved;
    public UnityEvent onAllAnchorsResolved;
    public UnityEvent onGameStarted;

    // ---- API pour l'interface
    public event Action<AppPhase> PhaseChanged;
    public event Action<string> StatusChanged;
    public event Action<bool> GameReadyChanged;

    public AppPhase Phase { get; private set; } = AppPhase.Menu;
    public string Status { get; private set; } = "";
    public bool GameReady { get; private set; }
    public IReadOnlyList<AnchorSlot> Anchors => anchors;

    static readonly Color[] Palette =
    {
        new Color(1.00f, 0.30f, 0.30f),
        new Color(0.30f, 0.65f, 1.00f),
        new Color(1.00f, 0.75f, 0.20f),
        new Color(0.35f, 0.95f, 0.45f),
    };

    // ---- état Calage
    int calageIndex;
    bool calageBusy;
    string calageMessage = "";
    float nextQualityRefresh;
    readonly List<AnchorRecord> pendingRecords = new List<AnchorRecord>();

    static bool InEditor
    {
        get
        {
#if UNITY_EDITOR
            return true;
#else
            return false;
#endif
        }
    }

    bool Simulating => InEditor && simulateInEditor;

    // ------------------------------------------------------------------ cycle de vie

    void Start()
    {
        if (anchorManager == null) anchorManager = FindFirstObjectByType<ARAnchorManager>();
        if (raycastManager == null) raycastManager = FindFirstObjectByType<ARRaycastManager>();

        foreach (var slot in anchors)
            if (slot.spawnPoint != null)
                slot.spawnPoint.gameObject.SetActive(false);

        SetStatus("Choisis une phase : Calage, Recalage ou Jeu.");
    }

    void Update()
    {
        switch (Phase)
        {
            case AppPhase.Calage:
                UpdateCalage();
                break;
            case AppPhase.Recalage:
            case AppPhase.Jeu:
                RefreshVisibility();
                break;
        }
    }

    void OnDestroy()
    {
        CancelPromises();
    }

    // ------------------------------------------------------------------ boutons

    public void StartCalage()
    {
        StopRunningWork();
        ClearAnchors();
        SetReady(false);
        SetPhase(AppPhase.Calage);

        calageIndex = 0;
        pendingRecords.Clear();

        if (Simulating)
        {
            SetStatus("Calage indisponible dans l'éditeur (simulation active).");
            return;
        }
        if (!CheckSceneSetup(needRaycast: true))
            return;

        SetCalageMessage(PromptForSlot());
    }

    public void StartRecalage()
    {
        StopRunningWork();
        SetPhase(AppPhase.Recalage);
        StartCoroutine(RecalageRoutine());
    }

    public void StartGame()
    {
        if (!GameReady)
        {
            SetStatus("Le Jeu n'est accessible qu'une fois les 4 ancres récupérées (Recalage).");
            return;
        }

        StopRunningWork();
        SetPhase(AppPhase.Jeu);
        SetStatus("Jeu en cours.");
        onGameStarted?.Invoke();
    }

    public bool TryGetSpawn(string label, out Transform spawn)
    {
        foreach (var slot in anchors)
        {
            if (slot.label == label && slot.resolved)
            {
                spawn = slot.spawnPoint;
                return true;
            }
        }
        spawn = null;
        return false;
    }

    // ------------------------------------------------------------------ phase 1 : Calage

    string PromptForSlot()
    {
        return $"Calage {calageIndex + 1}/{anchors.Count} : « {anchors[calageIndex].label} ».\n" +
               "Filme la zone sous plusieurs angles, puis touche l'écran sur le sol détecté.";
    }

    void UpdateCalage()
    {
        if (Simulating || calageBusy || calageIndex >= anchors.Count || anchorManager == null || raycastManager == null)
            return;

        if (Time.unscaledTime >= nextQualityRefresh)
        {
            nextQualityRefresh = Time.unscaledTime + 0.5f;
            RefreshCalageStatus();
        }

        if (TryGetTap(out Vector2 pos, out int touchId) && !IsOverUI(touchId))
            _ = PlaceAndHost(pos);
    }

    async Awaitable PlaceAndHost(Vector2 screenPos)
    {
        calageBusy = true;
        AnchorSlot slot = anchors[calageIndex];
        try
        {
            var hits = new List<ARRaycastHit>();
            if (!raycastManager.Raycast(screenPos, hits, TrackableType.PlaneWithinPolygon))
            {
                SetCalageMessage("Aucun plan détecté à cet endroit. Bouge le téléphone et réessaie.");
                return;
            }

            Transform cam = GetCameraTransform();
            if (cam != null &&
                anchorManager.EstimateFeatureMapQualityForHosting(new Pose(cam.position, cam.rotation)) < minQuality)
            {
                SetCalageMessage("Qualité de la zone insuffisante. Tourne autour de l'endroit, puis réessaie.");
                return;
            }

            var added = await anchorManager.TryAddAnchorAsync(hits[0].pose);
            if (!added.status.IsSuccess() || added.value == null)
            {
                SetCalageMessage("Impossible de créer l'ancre locale. Réessaie.");
                return;
            }

            slot.localAnchor = added.value;
            slot.marker = CreateMarker(calageIndex, slot.localAnchor.transform, Vector3.zero);
            SetCalageMessage($"Hébergement de « {slot.label} »... garde la zone dans le champ de la caméra.");

            HostCloudAnchorPromise promise = anchorManager.HostCloudAnchorAsync(slot.localAnchor, ttlDays);
            while (promise.State == PromiseState.Pending)
                await Awaitable.NextFrameAsync(destroyCancellationToken);

            HostCloudAnchorResult result = promise.State == PromiseState.Done ? promise.Result : null;
            if (result == null ||
                result.CloudAnchorState != CloudAnchorState.Success ||
                string.IsNullOrEmpty(result.CloudAnchorId))
            {
                CloudAnchorState state = result != null ? result.CloudAnchorState : CloudAnchorState.ErrorInternal;
                Debug.LogError($"[GameManager] Hébergement '{slot.label}' échoué : {state}");
                DiscardLocalAnchor(slot);
                SetCalageMessage($"Échec de l'hébergement ({state}). {Explain(state)}\nTouche l'écran pour réessayer.");
                return;
            }

            pendingRecords.Add(new AnchorRecord
            {
                label = slot.label,
                cloudAnchorId = result.CloudAnchorId,
                hostedAtUtc = DateTime.UtcNow.ToString("o"),
                ttlDays = ttlDays,
            });
            slot.cloudAnchorId = result.CloudAnchorId;
            calageIndex++;

            if (calageIndex >= anchors.Count)
            {
                AnchorStore.Save(new AnchorFile { anchors = new List<AnchorRecord>(pendingRecords) });
                SetCalageMessage($"Calage terminé : {anchors.Count} ancres enregistrées.\nPasse au Recalage pour les vérifier.");
            }
            else
            {
                SetCalageMessage($"« {slot.label} » enregistrée.\n{PromptForSlot()}");
            }
        }
        catch (OperationCanceledException)
        {
            // L'objet est détruit : rien à faire.
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            DiscardLocalAnchor(slot);
            SetCalageMessage("Erreur pendant le calage : " + e.Message);
        }
        finally
        {
            calageBusy = false;
        }
    }

    void DiscardLocalAnchor(AnchorSlot slot)
    {
        if (slot.marker != null) Destroy(slot.marker);
        slot.marker = null;
        if (slot.localAnchor != null && anchorManager != null)
            anchorManager.TryRemoveAnchor(slot.localAnchor);
        slot.localAnchor = null;
    }

    void SetCalageMessage(string message)
    {
        calageMessage = message;
        RefreshCalageStatus();
    }

    void RefreshCalageStatus()
    {
        string text = calageMessage;
        if (anchorManager != null && !calageBusy && calageIndex < anchors.Count)
        {
            Transform cam = GetCameraTransform();
            if (cam != null)
            {
                var q = anchorManager.EstimateFeatureMapQualityForHosting(new Pose(cam.position, cam.rotation));
                text += "\nQualité de la zone : " + QualityLabel(q);
            }
        }
        SetStatus(text);
    }

    static string QualityLabel(FeatureMapQuality q)
    {
        switch (q)
        {
            case FeatureMapQuality.Good: return "bonne";
            case FeatureMapQuality.Sufficient: return "suffisante";
            default: return "insuffisante";
        }
    }

    // ------------------------------------------------------------------ phase 2 : Recalage

    IEnumerator RecalageRoutine()
    {
        AnchorFile file = null;
        yield return AnchorStore.Load(f => file = f);
        ApplyFile(file);

        if (Simulating)
        {
            for (int i = 0; i < anchors.Count; i++)
            {
                var slot = anchors[i];
                if (slot.spawnPoint == null || slot.resolved) continue;
                slot.marker = CreateMarker(i, null, Vector3.zero);
                slot.marker.transform.position = slot.spawnPoint.position;
                slot.resolved = true;
            }
            RefreshVisibility();
            UpdateReady();
            SetStatus("Éditeur : ancres simulées. Le bouton Jeu est disponible.");
            yield break;
        }

        if (!CheckSceneSetup(needRaycast: false))
            yield break;

        int missing = 0;
        foreach (var slot in anchors)
            if (slot.spawnPoint == null || string.IsNullOrWhiteSpace(slot.cloudAnchorId))
                missing++;
        if (missing > 0)
        {
            SetStatus($"{missing} ancre(s) sans ID : lance d'abord le Calage.");
            yield break;
        }

        SetStatus("Initialisation AR... Filme l'environnement.");
        while (ARSession.state != ARSessionState.SessionTracking)
            yield return null;

        UpdateRecalageStatus();
        UpdateReady(); // si tout était déjà résolu lors d'un passage précédent
        foreach (var slot in anchors)
            if (!slot.resolved)
                StartCoroutine(ResolveRoutine(slot));
    }

    void ApplyFile(AnchorFile file)
    {
        if (file == null)
            return;

        bool changed = false;
        for (int i = 0; i < anchors.Count; i++)
        {
            AnchorRecord rec = file.anchors.Find(r => r.label == anchors[i].label);
            if (rec == null && i < file.anchors.Count)
                rec = file.anchors[i];
            if (rec != null && !string.IsNullOrWhiteSpace(rec.cloudAnchorId) &&
                anchors[i].cloudAnchorId != rec.cloudAnchorId)
            {
                // Nouvel ID : l'ancienne ancre résolue n'est plus valable.
                DestroyCloudAnchor(anchors[i]);
                anchors[i].resolved = false;
                anchors[i].cloudAnchorId = rec.cloudAnchorId;
                changed = true;
            }
        }

        if (changed)
            SetReady(false);
    }

    IEnumerator ResolveRoutine(AnchorSlot slot)
    {
        string id = slot.cloudAnchorId.Trim();

        for (int attempt = 0; attempt <= maxRetries; attempt++)
        {
            slot.promise = anchorManager.ResolveCloudAnchorAsync(id);
            yield return slot.promise;

            if (slot.promise.State == PromiseState.Cancelled)
                yield break;

            ResolveCloudAnchorResult result = slot.promise.Result;
            slot.promise = null;

            if (result.CloudAnchorState == CloudAnchorState.Success && result.Anchor != null)
            {
                OnResolved(slot, result.Anchor);
                yield break;
            }

            Debug.LogWarning($"[GameManager] '{slot.label}' : résolution échouée " +
                             $"({result.CloudAnchorState}), tentative {attempt + 1}/{maxRetries + 1}");

            if (!IsRetryable(result.CloudAnchorState) || attempt == maxRetries)
            {
                Debug.LogError($"[GameManager] '{slot.label}' : abandon. {Explain(result.CloudAnchorState)}");
                SetStatus($"Échec « {slot.label} » : {result.CloudAnchorState}.\n{Explain(result.CloudAnchorState)}");
                yield break;
            }

            yield return new WaitForSeconds(retryDelaySeconds);
        }
    }

    void OnResolved(AnchorSlot slot, ARCloudAnchor anchor)
    {
        slot.anchor = anchor;
        slot.resolved = true;

        if (slot.spawnPoint != null)
        {
            if (!slot.parentSaved)
            {
                slot.originalParent = slot.spawnPoint.parent;
                slot.originalLocalPos = slot.spawnPoint.localPosition;
                slot.originalLocalRot = slot.spawnPoint.localRotation;
                slot.parentSaved = true;
            }
            // Le spawn suit désormais l'ancre (ARCore corrige sa pose en continu).
            slot.spawnPoint.SetParent(anchor.transform, false);
            slot.spawnPoint.localPosition = slot.localPositionOffset;
            slot.spawnPoint.localRotation = Quaternion.Euler(slot.localEulerOffset);
        }

        if (slot.marker != null) Destroy(slot.marker);
        slot.marker = CreateMarker(anchors.IndexOf(slot), anchor.transform, slot.localPositionOffset);

        Debug.Log($"[GameManager] Ancre '{slot.label}' récupérée.");
        slot.onResolved?.Invoke(slot.spawnPoint);
        onAnchorResolved?.Invoke(slot.label, slot.spawnPoint);

        RefreshVisibility();
        UpdateRecalageStatus();
        UpdateReady();
    }

    void UpdateRecalageStatus()
    {
        int done = 0;
        foreach (var s in anchors)
            if (s.resolved) done++;

        SetStatus(done == anchors.Count
            ? $"Ancres récupérées : {done}/{anchors.Count}. Le bouton Jeu est disponible."
            : $"Ancres récupérées : {done}/{anchors.Count}. Scanne l'environnement autour des zones de jeu.");
    }

    void UpdateReady()
    {
        bool ready = anchors.Count > 0;
        foreach (var s in anchors)
            if (s.spawnPoint == null || !s.resolved)
                ready = false;

        bool changed = ready != GameReady;
        SetReady(ready);
        if (ready && changed)
            onAllAnchorsResolved?.Invoke();
    }

    void SetReady(bool ready)
    {
        if (GameReady == ready) return;
        GameReady = ready;
        GameReadyChanged?.Invoke(ready);
    }

    // ------------------------------------------------------------------ visibilité

    void SetPhase(AppPhase phase)
    {
        Phase = phase;
        RefreshVisibility();
        PhaseChanged?.Invoke(phase);
    }

    void RefreshVisibility()
    {
        bool showMarkers = Phase == AppPhase.Calage || Phase == AppPhase.Recalage;
        foreach (var slot in anchors)
        {
            bool tracked = slot.anchor == null || slot.anchor.trackingState != TrackingState.None;

            if (slot.marker != null)
                SetActiveIfChanged(slot.marker, showMarkers && tracked);

            if (slot.spawnPoint != null)
            {
                bool show = Phase == AppPhase.Jeu && slot.resolved && (!hideWhenTrackingLost || tracked);
                SetActiveIfChanged(slot.spawnPoint.gameObject, show);
            }
        }
    }

    static void SetActiveIfChanged(GameObject go, bool active)
    {
        if (go.activeSelf != active)
            go.SetActive(active);
    }

    // ------------------------------------------------------------------ nettoyage

    void StopRunningWork()
    {
        StopAllCoroutines();
        CancelPromises();
    }

    void CancelPromises()
    {
        foreach (var slot in anchors)
        {
            if (slot.promise != null && slot.promise.State == PromiseState.Pending)
                slot.promise.Cancel();
            slot.promise = null;
        }
    }

    void ClearAnchors()
    {
        foreach (var slot in anchors)
        {
            DiscardLocalAnchor(slot);
            DestroyCloudAnchor(slot);
            slot.resolved = false;
            if (slot.spawnPoint != null)
                slot.spawnPoint.gameObject.SetActive(false);
        }
    }

    void DestroyCloudAnchor(AnchorSlot slot)
    {
        if (slot.marker != null) Destroy(slot.marker);
        slot.marker = null;

        if (slot.spawnPoint != null && slot.parentSaved)
        {
            slot.spawnPoint.SetParent(slot.originalParent, false);
            slot.spawnPoint.localPosition = slot.originalLocalPos;
            slot.spawnPoint.localRotation = slot.originalLocalRot;
            slot.parentSaved = false;
        }

        if (slot.anchor != null) Destroy(slot.anchor.gameObject);
        slot.anchor = null;
    }

    // ------------------------------------------------------------------ utilitaires

    GameObject CreateMarker(int index, Transform parent, Vector3 localPos)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = "Marker_" + (index + 1);
        Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = Vector3.one * markerDiameter;

        var rend = go.GetComponent<Renderer>();
        if (markerMaterial != null)
            rend.sharedMaterial = markerMaterial;

        var block = new MaterialPropertyBlock();
        Color c = Palette[index % Palette.Length];
        block.SetColor("_BaseColor", c);
        block.SetColor("_Color", c);
        rend.SetPropertyBlock(block);
        return go;
    }

    bool CheckSceneSetup(bool needRaycast)
    {
        if (anchorManager == null)
        {
            Fail("ARAnchorManager introuvable dans la scène.");
            return false;
        }
        if (needRaycast && raycastManager == null)
        {
            Fail("ARRaycastManager introuvable dans la scène.");
            return false;
        }
        return true;
    }

    Transform GetCameraTransform()
    {
        var camMgr = FindFirstObjectByType<ARCameraManager>();
        if (camMgr != null) return camMgr.transform;
        return Camera.main != null ? Camera.main.transform : null;
    }

    static bool TryGetTap(out Vector2 pos, out int touchId)
    {
        pos = default;
        touchId = -1;

        var ts = Touchscreen.current;
        if (ts != null && ts.primaryTouch.press.wasPressedThisFrame)
        {
            pos = ts.primaryTouch.position.ReadValue();
            touchId = ts.primaryTouch.touchId.ReadValue();
            return true;
        }

        var mouse = Mouse.current;
        if (mouse != null && mouse.leftButton.wasPressedThisFrame)
        {
            pos = mouse.position.ReadValue();
            return true;
        }
        return false;
    }

    static bool IsOverUI(int touchId)
    {
        var es = EventSystem.current;
        if (es == null) return false;
        return touchId >= 0 ? es.IsPointerOverGameObject(touchId) : es.IsPointerOverGameObject();
    }

    static bool IsRetryable(CloudAnchorState state)
    {
        return state == CloudAnchorState.ErrorInternal
            || state == CloudAnchorState.ErrorResourceExhausted
            || state == CloudAnchorState.ErrorHostingServiceUnavailable;
    }

    static string Explain(CloudAnchorState state)
    {
        switch (state)
        {
            case CloudAnchorState.ErrorNotAuthorized:
                return "Clé d'API refusée : vérifier la clé (Project Settings > ARCore Extensions), " +
                       "l'API ARCore sur Google Cloud et les restrictions (package + SHA-1).";
            case CloudAnchorState.ErrorResolvingCloudIdNotFound:
                return "ID introuvable ou expiré (avec une clé d'API, l'ancre vit 1 jour max) : refais le Calage.";
            case CloudAnchorState.ErrorResolvingPackageTooOld:
            case CloudAnchorState.ErrorResolvingPackageTooNew:
                return "Version du SDK ARCore différente de celle qui a hébergé l'ancre.";
            case CloudAnchorState.ErrorHostingServiceUnavailable:
            case CloudAnchorState.ErrorInternal:
            case CloudAnchorState.ErrorResourceExhausted:
                return "Problème réseau ou serveur : vérifie la connexion.";
            default:
                return "Voir CloudAnchorState.";
        }
    }

    void Fail(string message)
    {
        Debug.LogError("[GameManager] " + message);
        SetStatus(message);
    }

    void SetStatus(string message)
    {
        if (Status == message) return;
        Status = message;
        StatusChanged?.Invoke(message);
    }
}
