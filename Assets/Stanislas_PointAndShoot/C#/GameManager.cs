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

public enum AppPhase { Menu, Calage, Jeu }

/// <summary>
/// Chef d'orchestre. Le joueur ne pose jamais d'ancre : elles sont préparées à l'avance.
///
///  1. Calage (développeur, sur le téléphone) : pour chaque activité, on touche l'écran sur un plan
///     détecté, puis « Valider l'ancre ». L'ancre est hébergée chez Google (Cloud Anchor) et son ID,
///     avec sa pose, est ajouté tout de suite à ancres.json (sur le téléphone).
///  2. Recaler (développeur, dans Unity, composant AnchorRecalibration) : on importe ancres.json, on
///     recale les ancres sur les spawns de la scène, puis on enregistre le résultat dans
///     Assets/StreamingAssets/ancres.json (il part dans le build).
///  3. Jeu (joueur) : le recalage est automatique. Toutes les ancres sont recherchées en même temps ;
///     dès qu'une est reconnue, le spawn de son activité est placé dessus et activé.
///
/// Pré-requis scène : XR Origin + ARSession + ARAnchorManager + ARRaycastManager + ARPlaneManager
/// + ARCoreExtensions (config avec Cloud Anchor Mode = Enabled).
/// </summary>
public class GameManager : MonoBehaviour
{
    [Serializable]
    public class AnchorSlot
    {
        [Tooltip("Nom de l'activité. Sert aussi de clé dans le JSON : ne pas renommer après un Calage.")]
        public string label;

        [Tooltip("Cloud Anchor ID. Rempli automatiquement depuis ancres.json.")]
        public string cloudAnchorId;

        [Tooltip("Empty GameObject servant de spawn à l'activité (la cible du Recaler). " +
                 "Inactif tant que son ancre n'est pas reconnue en phase Jeu.")]
        public Transform spawnPoint;

        [Tooltip("Décalage de secours par rapport à l'ancre, utilisé seulement si ancres.json n'a pas été " +
                 "recalé dans Unity (sinon c'est le décalage calculé par le Recaler qui s'applique).")]
        public Vector3 localPositionOffset;
        public Vector3 localEulerOffset;

        [Header("Activité")]
        [Tooltip("Prefab de l'activité. Il est instancié sous le spawn, seulement quand l'ancre est reconnue.")]
        public GameObject activityPrefab;
        [Tooltip("Recentre le prefab sur le spawn : ses meshes sont posés sur le spawn (centre en X/Z, bas en Y), " +
                 "quel que soit l'endroit où ils se trouvaient dans la scène d'origine du prefab.")]
        public bool recenterActivityOnSpawn = true;
        [Tooltip("Réglage fin de la position de l'activité par rapport au spawn (repère du spawn).")]
        public Vector3 activityOffset;
        public Vector3 activityEulerOffset;

        [Tooltip("Appelé quand l'ancre est reconnue : l'activité est chargée sur ce spawn.")]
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
        [NonSerialized] public GameObject activityInstance;
        [NonSerialized] public bool hasRecaledOffset;
        [NonSerialized] public Vector3 recaledPosition;
        [NonSerialized] public Quaternion recaledRotation = Quaternion.identity;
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
    [Tooltip("Qualité minimale de la zone filmée avant d'accepter d'héberger une ancre.")]
    [SerializeField] FeatureMapQuality minQuality = FeatureMapQuality.Sufficient;

    [Header("Version du build")]
    [Tooltip("Build limité au Calage : placer les ancres, les héberger (Cloud Anchors) et enregistrer leurs coordonnées " +
             "dans _json/ancres.json. Le Jeu (et sa recherche automatique des ancres) est désactivé et son bouton masqué.")]
    [SerializeField] bool calageOnlyBuild = false;
    [Tooltip("Lance le Jeu dès le démarrage, sans bouton : l'application cherche les ancres toute seule.")]
    [SerializeField] bool autoStartGame = true;

    [Header("Jeu : recalage automatique (résolution des ancres)")]
    [SerializeField] int maxRetries = 3;
    [SerializeField] float retryDelaySeconds = 3f;

    [Header("Sphères de contrôle")]
    [Tooltip("Matériau des sphères (URP/Lit ou Unlit). Une couleur différente est appliquée par ancre.")]
    [SerializeField] Material markerMaterial;
    [SerializeField] float markerDiameter = 0.15f;
    [Tooltip("Garde la sphère visible sur chaque ancre reconnue pendant le Jeu (utile tant que les activités " +
             "n'existent pas). À décocher pour la version finale.")]
    [SerializeField] bool showMarkersInGame = true;

    [Header("Jeu")]
    [Tooltip("Masque le spawn si ARCore perd complètement l'ancre.")]
    [SerializeField] bool hideWhenTrackingLost = false;

    [Header("Debug")]
    [Tooltip("Dans l'éditeur (pas d'ARCore) : le Jeu active tout de suite les spawns tels quels.")]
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
    /// <summary>Build limité à la phase Calage : le Jeu n'est pas pris en compte.</summary>
    public bool CalageOnlyBuild => calageOnlyBuild;
    public string Status { get; private set; } = "";
    /// <summary>Vrai quand un ancres.json avec au moins un ID est disponible : le Jeu est accessible.</summary>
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
    int calageSession;
    bool calageBusy;
    bool calageReady;                      // JSON existant chargé : on peut poser
    AnchorFile calageFile = new AnchorFile();
    string calageMessage = "";
    float nextQualityRefresh;

    // Identifie cette session AR : toutes les ancres posées pendant un même lancement partagent le même repère.
    readonly string calageSessionId = Guid.NewGuid().ToString("N");
    bool calageStaleWarning;               // le JSON contient des ancres d'une autre session (repères incompatibles)

    // ---- état Jeu
    bool allResolvedNotified;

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

        if (calageOnlyBuild)
        {
            SetStatus("Appuie sur Calage pour placer les ancres sur les plans ciblés.");
            return;
        }

        if (autoStartGame)
        {
            SetStatus("Chargement des ancres...");
            StartCoroutine(AutoStartGame());
            return;
        }

        SetStatus("Appuie sur Jeu pour retrouver les ancres, ou sur Calage (développeur) pour les placer.");
        StartCoroutine(RefreshReadyFromFile());
    }

    void Update()
    {
        switch (Phase)
        {
            case AppPhase.Calage:
                UpdateCalage();
                break;
            case AppPhase.Jeu:
                RefreshVisibility();
                break;
        }
    }

    IEnumerator AutoStartGame()
    {
        yield return RefreshReadyFromFile();
        if (!GameReady)
        {
            SetStatus("Aucun ancres.json dans l'application : impossible de retrouver les ancres.");
            yield break;
        }
        StartGame();
    }

    /// <summary>Le bouton Jeu est accessible dès qu'un ancres.json contenant des IDs existe.</summary>
    IEnumerator RefreshReadyFromFile()
    {
        if (Simulating)
        {
            SetReady(true);
            yield break;
        }

        AnchorFile file = null;
        yield return AnchorStore.Load(f => file = f, preferShipped: true);
        SetReady(HasAnyId(file));
    }

    static bool HasAnyId(AnchorFile file)
    {
        if (file == null)
            return false;
        foreach (var r in file.anchors)
            if (!string.IsNullOrWhiteSpace(r.cloudAnchorId))
                return true;
        return false;
    }

    void OnDestroy()
    {
        CancelPromises();
    }

    // ------------------------------------------------------------------ boutons de phase

    public void StartCalage()
    {
        StopRunningWork();
        ClearAnchors();
        allResolvedNotified = false;
        SetPhase(AppPhase.Calage);

        calageSession++;       // invalide un éventuel hébergement encore en cours
        calageBusy = false;
        calageReady = false;
        calageIndex = 0;
        calageFile = new AnchorFile();

        if (Simulating)
        {
            SetStatus("Calage indisponible dans l'éditeur (simulation active).");
            return;
        }
        if (!CheckSceneSetup(needRaycast: true))
            return;

        StartCoroutine(CalageInit(calageSession));
    }

    /// <summary>Bouton Jeu : lance la recherche automatique des ancres (le recalage se fait en jouant).</summary>
    public void StartGame()
    {
        if (calageOnlyBuild)
        {
            SetStatus("Le Jeu n'est pas disponible dans cette version : seul le Calage est actif.");
            return;
        }
        if (!GameReady)
        {
            SetStatus("Jeu indisponible : aucun ancres.json. Fais d'abord le Calage (développeur).");
            return;
        }

        StopRunningWork();
        ClearCalagePreviews();
        allResolvedNotified = false;
        SetPhase(AppPhase.Jeu);
        StartCoroutine(GameRoutine());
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

    IEnumerator CalageInit(int session)
    {
        SetStatus("Chargement des ancres déjà enregistrées...");
        AnchorFile file = null;
        yield return AnchorStore.Load(f => file = f);
        if (session != calageSession)
            yield break;

        calageFile = file ?? new AnchorFile();
        // Les ancres déjà enregistrées par une autre session AR n'ont pas le même repère que celles
        // qu'on va poser maintenant : le Recaler dans Unity ne pourrait pas les combiner.
        calageStaleWarning = calageFile.anchors.Exists(r => r.calageSessionId != calageSessionId);
        calageReady = true;
        SetCalageMessage(PromptForSlot());
    }

    string PromptForSlot()
    {
        AnchorSlot slot = anchors[calageIndex];
        string text = $"Calage {calageIndex + 1}/{anchors.Count} : « {slot.label} ».\n" +
                      "Touche l'écran sur le sol détecté pour placer l'ancre, puis appuie sur Valider l'ancre.";
        if (FindRecord(slot.label) != null)
            text += "\n(Une ancre est déjà enregistrée : la valider la remplacera.)";
        if (calageStaleWarning)
            text += "\nAttention : ancres.json contient des ancres d'une session précédente. " +
                    "Pour un Recaler correct, repose les 4 ancres dans cette même session.";
        return text;
    }

    AnchorRecord FindRecord(string label)
    {
        return calageFile.anchors.Find(r => r.label == label);
    }

    int SlotIndex(string label)
    {
        int i = anchors.FindIndex(s => s.label == label);
        return i < 0 ? int.MaxValue : i;
    }

    bool HasPreview => calageIndex < anchors.Count && anchors[calageIndex].localAnchor != null;

    /// <summary>Une position est posée pour l'ancre en cours : on peut la valider (héberger + enregistrer).</summary>
    public bool CanValidateAnchor =>
        Phase == AppPhase.Calage && calageReady && !calageBusy && !Simulating && HasPreview;

    /// <summary>Peut-on annuler (aperçu en cours, sinon dernière ancre enregistrée) ?</summary>
    public bool CanUndoCalage =>
        Phase == AppPhase.Calage && calageReady && !calageBusy && !Simulating &&
        (HasPreview || calageIndex > 0);

    void UpdateCalage()
    {
        if (Simulating || !calageReady || calageBusy || calageIndex >= anchors.Count ||
            anchorManager == null || raycastManager == null)
            return;

        if (Time.unscaledTime >= nextQualityRefresh)
        {
            nextQualityRefresh = Time.unscaledTime + 0.5f;
            RefreshCalageStatus();
        }

        if (TryGetTap(out Vector2 pos, out int touchId) && !IsOverUI(touchId))
            _ = PlacePreview(pos);
    }

    /// <summary>Touche sur le sol : pose (ou déplace) l'aperçu de l'ancre en cours. Rien n'est enregistré.</summary>
    async Awaitable PlacePreview(Vector2 screenPos)
    {
        calageBusy = true;
        int session = calageSession;
        try
        {
            var hits = new List<ARRaycastHit>();
            if (!raycastManager.Raycast(screenPos, hits, TrackableType.PlaneWithinPolygon))
            {
                SetCalageMessage("Aucun plan détecté à cet endroit. Bouge le téléphone et réessaie.");
                return;
            }

            var added = await anchorManager.TryAddAnchorAsync(hits[0].pose);
            if (session != calageSession)
            {
                // Le Calage a été relancé pendant la création : on jette cette ancre.
                if (added.value != null)
                    anchorManager.TryRemoveAnchor(added.value);
                return;
            }
            if (!added.status.IsSuccess() || added.value == null)
            {
                SetCalageMessage("Impossible de créer l'ancre locale. Réessaie.");
                return;
            }

            AnchorSlot slot = anchors[calageIndex];
            DiscardLocalAnchor(slot); // ancien aperçu éventuel
            slot.localAnchor = added.value;
            slot.marker = CreateMarker(calageIndex, slot.localAnchor.transform, Vector3.zero);
            SetCalageMessage($"Position de « {slot.label} » posée.\n" +
                             "Touche ailleurs pour la déplacer, ou appuie sur Valider l'ancre.");
        }
        catch (OperationCanceledException)
        {
            // L'objet est détruit : rien à faire.
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            SetCalageMessage("Erreur pendant le calage : " + e.Message);
        }
        finally
        {
            if (session == calageSession)
                calageBusy = false;
        }
    }

    /// <summary>Bouton « Valider l'ancre » : héberge l'ancre posée et l'ajoute immédiatement au JSON.</summary>
    public void ValidateAnchor()
    {
        if (!CanValidateAnchor)
            return;
        _ = HostAndSave();
    }

    async Awaitable HostAndSave()
    {
        calageBusy = true;
        int session = calageSession;
        AnchorSlot slot = anchors[calageIndex];
        try
        {
            Transform cam = GetCameraTransform();
            if (cam != null)
            {
                if (!TryEstimateQuality(cam, out FeatureMapQuality quality, out string trackingProblem))
                {
                    SetCalageMessage(trackingProblem + "\nAppuie à nouveau sur Valider l'ancre quand le suivi est rétabli.");
                    return;
                }
                if (quality < minQuality)
                {
                    SetCalageMessage("Qualité de la zone insuffisante. Tourne autour de l'endroit, " +
                                     "puis appuie à nouveau sur Valider l'ancre.");
                    return;
                }
            }

            SetCalageMessage($"Hébergement de « {slot.label} »... garde la zone dans le champ de la caméra.");
            HostCloudAnchorPromise promise = anchorManager.HostCloudAnchorAsync(slot.localAnchor, ttlDays);
            while (promise.State == PromiseState.Pending)
                await Awaitable.NextFrameAsync(destroyCancellationToken);

            if (session != calageSession)
                return; // Calage relancé : cet ID ne doit pas être enregistré.

            HostCloudAnchorResult result = promise.State == PromiseState.Done ? promise.Result : null;
            if (result == null ||
                result.CloudAnchorState != CloudAnchorState.Success ||
                string.IsNullOrEmpty(result.CloudAnchorId))
            {
                CloudAnchorState state = result != null ? result.CloudAnchorState : CloudAnchorState.ErrorInternal;
                Debug.LogError($"[GameManager] Hébergement '{slot.label}' échoué : {state}");
                SetCalageMessage($"Échec de l'hébergement ({state}). {Explain(state)}\n" +
                                 "Appuie sur Valider l'ancre pour réessayer, ou touche ailleurs pour la déplacer.");
                return;
            }

            // Pose de l'ancre dans le repère de la session AR (= repère local de l'XR Origin, celui que
            // ARCore utilise), pour que le Recaler dans Unity puisse la placer par rapport aux autres.
            Transform space = anchorManager.transform;
            Transform at = slot.localAnchor.transform;

            // Enregistrement immédiat : on ajoute (ou remplace) cette ancre dans le JSON.
            calageFile.anchors.RemoveAll(r => r.label == slot.label);
            calageFile.anchors.Add(new AnchorRecord
            {
                label = slot.label,
                cloudAnchorId = result.CloudAnchorId,
                hostedAtUtc = DateTime.UtcNow.ToString("o"),
                ttlDays = ttlDays,
                calageSessionId = calageSessionId,
                position = space.InverseTransformPoint(at.position),
                rotation = Quaternion.Inverse(space.rotation) * at.rotation,
            });
            calageFile.anchors.Sort((a, b) => SlotIndex(a.label).CompareTo(SlotIndex(b.label)));
            // Le Calage change les ancres : les décalages d'un ancien Recaler ne sont plus valables.
            calageFile.recaled = false;
            foreach (var r in calageFile.anchors)
                r.hasOffset = false;
            AnchorStore.Save(calageFile);
            if (!calageOnlyBuild)
                SetReady(true);

            slot.cloudAnchorId = result.CloudAnchorId;
            calageIndex++;

            if (calageIndex >= anchors.Count)
                SetCalageMessage($"Calage terminé : {anchors.Count} ancres hébergées (Cloud Anchors).\n" +
                                 $"Coordonnées enregistrées dans {AnchorStore.FolderName}/{AnchorStore.FileName}\n" +
                                 "(Unity > AnchorRecalibration > Importer depuis le téléphone).");
            else
                SetCalageMessage($"« {slot.label} » enregistrée ({calageIndex}/{anchors.Count}).\n{PromptForSlot()}");
        }
        catch (OperationCanceledException)
        {
            // L'objet est détruit : rien à faire.
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            SetCalageMessage("Erreur pendant l'hébergement : " + e.Message);
        }
        finally
        {
            if (session == calageSession)
                calageBusy = false;
        }
    }

    /// <summary>
    /// Annule l'aperçu en cours ; s'il n'y en a pas, annule la dernière ancre enregistrée
    /// (elle est aussi retirée du JSON) pour pouvoir la reposer.
    /// </summary>
    public void UndoLastAnchor()
    {
        if (!CanUndoCalage)
            return;

        if (HasPreview)
        {
            DiscardLocalAnchor(anchors[calageIndex]);
            SetCalageMessage($"Position annulée.\n{PromptForSlot()}");
            return;
        }

        calageIndex--;
        AnchorSlot slot = anchors[calageIndex];
        DiscardLocalAnchor(slot);
        slot.cloudAnchorId = "";
        if (calageFile.anchors.RemoveAll(r => r.label == slot.label) > 0)
        {
            calageFile.recaled = false;
            foreach (var r in calageFile.anchors)
                r.hasOffset = false;
            AnchorStore.Save(calageFile);
            if (!calageOnlyBuild)
                SetReady(HasAnyId(calageFile));
        }

        SetCalageMessage($"Ancre « {slot.label} » annulée et retirée du JSON.\n{PromptForSlot()}");
    }

    void DiscardLocalAnchor(AnchorSlot slot)
    {
        if (slot.marker != null) Destroy(slot.marker);
        slot.marker = null;
        if (slot.localAnchor != null && anchorManager != null)
            anchorManager.TryRemoveAnchor(slot.localAnchor);
        slot.localAnchor = null;
    }

    /// <summary>En quittant le Calage : retire aperçus et ancres locales (le cloud et le JSON gardent tout).</summary>
    void ClearCalagePreviews()
    {
        foreach (var slot in anchors)
            if (slot.localAnchor != null && slot.anchor == null)
                DiscardLocalAnchor(slot);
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
                if (TryEstimateQuality(cam, out FeatureMapQuality q, out string trackingProblem))
                    text += "\nQualité de la zone : " + QualityLabel(q);
                else
                    text += "\n" + trackingProblem;
            }
        }
        SetStatus(text);
    }

    /// <summary>
    /// Estime la qualité de la zone, mais seulement si ARCore suit la caméra : sinon l'estimation échoue
    /// (ErrorNotTracking) et serait prise à tort pour une « qualité insuffisante ».
    /// </summary>
    bool TryEstimateQuality(Transform cam, out FeatureMapQuality quality, out string trackingProblem)
    {
        quality = FeatureMapQuality.Insufficient;
        trackingProblem = null;

        if (ARSession.state != ARSessionState.SessionTracking)
        {
            trackingProblem = "Suivi AR en cours d'initialisation... bouge lentement le téléphone.";
            return false;
        }

        switch (ARSession.notTrackingReason)
        {
            case NotTrackingReason.None:
                break;
            case NotTrackingReason.ExcessiveMotion:
                trackingProblem = "Suivi perdu : mouvement trop rapide. Ralentis.";
                return false;
            case NotTrackingReason.InsufficientLight:
                trackingProblem = "Suivi perdu : pas assez de lumière.";
                return false;
            case NotTrackingReason.InsufficientFeatures:
                trackingProblem = "Suivi perdu : surface trop uniforme. Filme une zone avec du relief ou des motifs.";
                return false;
            case NotTrackingReason.Relocalizing:
                trackingProblem = "Suivi perdu : relocalisation en cours. Reviens vers la zone déjà scannée.";
                return false;
            default:
                trackingProblem = "Suivi AR indisponible (" + ARSession.notTrackingReason + "). Bouge lentement le téléphone.";
                return false;
        }

        // ARCore Extensions transmet cette pose telle quelle à ARCore, qui attend la pose de la caméra
        // dans SON repère (celui de l'XR Origin), pas dans le repère monde d'Unity. Si l'XR Origin n'est
        // pas à l'identité (ici il est décalé), la pose monde pointe à des mètres de la zone scannée et
        // la qualité est toujours « insuffisante ». On convertit donc monde -> repère de l'XR Origin.
        Transform space = anchorManager.transform;
        var sessionPose = new Pose(
            space.InverseTransformPoint(cam.position),
            Quaternion.Inverse(space.rotation) * cam.rotation);

        quality = anchorManager.EstimateFeatureMapQualityForHosting(sessionPose);

        if ((int)quality != lastLoggedQuality)
        {
            lastLoggedQuality = (int)quality;
            Debug.Log($"[GameManager] Qualité de la zone : {quality}");
        }
        return true;
    }

    int lastLoggedQuality = -1;

    static string QualityLabel(FeatureMapQuality q)
    {
        switch (q)
        {
            case FeatureMapQuality.Good: return "bonne";
            case FeatureMapQuality.Sufficient: return "suffisante";
            default: return "insuffisante";
        }
    }

    // ------------------------------------------------------------------ phase 3 : Jeu (recalage automatique)

    IEnumerator GameRoutine()
    {
        AnchorFile file = null;
        // Jeu : le fichier livré avec l'application (recalé dans Unity) est la référence.
        yield return AnchorStore.Load(f => file = f, preferShipped: true);
        ApplyFile(file);

        if (Simulating)
        {
            // Éditeur : pas d'ARCore, on active les spawns tels quels (ils sont déjà bien placés dans la scène).
            for (int i = 0; i < anchors.Count; i++)
            {
                var slot = anchors[i];
                if (slot.spawnPoint == null || slot.resolved) continue;
                if (showMarkersInGame)
                {
                    slot.marker = CreateMarker(i, null, Vector3.zero);
                    slot.marker.transform.position = slot.spawnPoint.position;
                }
                slot.resolved = true;
                LoadActivity(slot);
                NotifyActivityLoaded(slot);
            }
            RefreshVisibility();
            UpdateGameStatus();
            onGameStarted?.Invoke();
            yield break;
        }

        if (!CheckSceneSetup(needRaycast: false))
            yield break;

        int missing = 0;
        foreach (var slot in anchors)
            if (slot.spawnPoint == null || string.IsNullOrWhiteSpace(slot.cloudAnchorId))
                missing++;
        if (missing == anchors.Count)
        {
            SetStatus("Aucune ancre dans ancres.json : fais d'abord le Calage.");
            yield break;
        }
        if (missing > 0)
            Debug.LogWarning($"[GameManager] {missing} activité(s) sans ID dans ancres.json (ou sans spawn) : ignorées.");

        SetStatus("Initialisation AR... Filme l'environnement.");
        while (ARSession.state != ARSessionState.SessionTracking)
            yield return null;

        UpdateGameStatus();
        onGameStarted?.Invoke();

        // Toutes les ancres sont cherchées en même temps : la première zone scannée charge son activité.
        foreach (var slot in anchors)
            if (!slot.resolved && slot.spawnPoint != null && !string.IsNullOrWhiteSpace(slot.cloudAnchorId))
                StartCoroutine(ResolveRoutine(slot));
    }

    /// <summary>Applique ancres.json aux emplacements : ID de l'ancre et décalage calculé par le Recaler.</summary>
    void ApplyFile(AnchorFile file)
    {
        if (file == null)
            return;

        foreach (var slot in anchors)
        {
            // La correspondance se fait uniquement par nom d'activité.
            AnchorRecord rec = file.anchors.Find(r => r.label == slot.label);
            if (rec == null || string.IsNullOrWhiteSpace(rec.cloudAnchorId))
                continue;

            if (slot.cloudAnchorId != rec.cloudAnchorId)
            {
                // Nouvel ID : l'ancienne ancre résolue n'est plus valable.
                DestroyCloudAnchor(slot);
                slot.resolved = false;
                slot.cloudAnchorId = rec.cloudAnchorId;
                allResolvedNotified = false;
            }

            slot.hasRecaledOffset = rec.hasOffset;
            slot.recaledPosition = rec.offsetPosition;
            slot.recaledRotation = rec.offsetRotation;
            if (!rec.hasOffset)
                Debug.LogWarning($"[GameManager] '{slot.label}' : ancres.json n'est pas recalé dans Unity. " +
                                 "Décalage de secours de l'Inspector utilisé.");
        }
    }

    IEnumerator ResolveRoutine(AnchorSlot slot)
    {
        string id = slot.cloudAnchorId.Trim();

        for (int attempt = 0; attempt <= maxRetries; attempt++)
        {
            // La promesse reste en attente tant que l'ancre n'est pas reconnue : le joueur peut mettre
            // un moment à arriver dans la bonne zone.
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

    /// <summary>L'ancre est reconnue : le spawn de l'activité se place dessus et l'activité est chargée.</summary>
    void OnResolved(AnchorSlot slot, ARCloudAnchor anchor)
    {
        slot.anchor = anchor;
        slot.resolved = true;

        Vector3 localPos = slot.hasRecaledOffset ? slot.recaledPosition : slot.localPositionOffset;
        Quaternion localRot = slot.hasRecaledOffset ? slot.recaledRotation : Quaternion.Euler(slot.localEulerOffset);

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
            slot.spawnPoint.localPosition = localPos;
            slot.spawnPoint.localRotation = localRot;
        }

        if (slot.marker != null) Destroy(slot.marker);
        slot.marker = showMarkersInGame ? CreateMarker(anchors.IndexOf(slot), anchor.transform, localPos) : null;

        LoadActivity(slot);
        Debug.Log($"[GameManager] Ancre '{slot.label}' reconnue : activité chargée.");
        NotifyActivityLoaded(slot);

        RefreshVisibility();
        UpdateGameStatus();
    }

    // ------------------------------------------------------------------ activités

    /// <summary>Instancie le prefab de l'activité sous le spawn (déjà placé sur l'ancre).</summary>
    void LoadActivity(AnchorSlot slot)
    {
        if (slot.activityPrefab == null || slot.spawnPoint == null || slot.activityInstance != null)
            return;

        GameObject instance = Instantiate(slot.activityPrefab, slot.spawnPoint);
        instance.name = slot.activityPrefab.name;
        instance.transform.localPosition = Vector3.zero;
        instance.transform.localRotation = Quaternion.identity;

        if (slot.recenterActivityOnSpawn)
            RecenterOnSpawn(instance, slot.spawnPoint);

        // Réglage fin, dans le repère du spawn.
        instance.transform.position += slot.spawnPoint.TransformVector(slot.activityOffset);
        instance.transform.rotation = slot.spawnPoint.rotation * Quaternion.Euler(slot.activityEulerOffset);

        slot.activityInstance = instance;
        Debug.Log($"[GameManager] Activité '{instance.name}' chargée sur '{slot.label}'.");
    }

    void UnloadActivity(AnchorSlot slot)
    {
        if (slot.activityInstance != null)
            Destroy(slot.activityInstance);
        slot.activityInstance = null;
    }

    /// <summary>
    /// Les prefabs d'activité viennent de scènes où leur contenu était posé n'importe où (ex. à 13 km de
    /// l'origine). On les ramène sur le spawn : centre des meshes en X/Z, bas des meshes à la hauteur du spawn.
    /// Les interfaces (Canvas) sont ignorées. Les objets inactifs comptent : ils apparaîtront pendant l'activité.
    /// </summary>
    static void RecenterOnSpawn(GameObject instance, Transform spawn)
    {
        if (!TryGetMeshBounds(instance, out Bounds bounds))
            return;

        Vector3 target = spawn.position;
        Vector3 delta = new Vector3(target.x - bounds.center.x, target.y - bounds.min.y, target.z - bounds.center.z);
        instance.transform.position += delta;
    }

    static bool TryGetMeshBounds(GameObject root, out Bounds bounds)
    {
        var points = new List<Vector3>();

        void Add(Bounds local, Transform t)
        {
            // Boîte locale -> 8 coins en monde (indépendant de l'état actif de l'objet).
            Vector3 c = local.center, e = local.extents;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = c + new Vector3((i & 1) == 0 ? -e.x : e.x, (i & 2) == 0 ? -e.y : e.y, (i & 4) == 0 ? -e.z : e.z);
                points.Add(t.TransformPoint(corner));
            }
        }

        foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            if (mf.sharedMesh != null && mf.GetComponent<Renderer>() != null && mf.GetComponentInParent<Canvas>(true) == null)
                Add(mf.sharedMesh.bounds, mf.transform);

        foreach (var sk in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            if (sk.sharedMesh != null && sk.GetComponentInParent<Canvas>(true) == null)
                Add(sk.sharedMesh.bounds, sk.transform);

        bounds = default;
        if (points.Count == 0)
            return false;

        bounds = new Bounds(points[0], Vector3.zero);
        for (int i = 1; i < points.Count; i++)
            bounds.Encapsulate(points[i]);
        return true;
    }

    void NotifyActivityLoaded(AnchorSlot slot)
    {
        slot.onResolved?.Invoke(slot.spawnPoint);
        onAnchorResolved?.Invoke(slot.label, slot.spawnPoint);

        if (!allResolvedNotified && AllResolved())
        {
            allResolvedNotified = true;
            onAllAnchorsResolved?.Invoke();
        }
    }

    bool AllResolved()
    {
        if (anchors.Count == 0)
            return false;
        foreach (var s in anchors)
            if (s.spawnPoint == null || !s.resolved)
                return false;
        return true;
    }

    void UpdateGameStatus()
    {
        int done = 0;
        string last = null;
        foreach (var s in anchors)
            if (s.resolved) { done++; last = s.label; }

        if (done == 0)
            SetStatus("Scanne la zone d'une activité pour la faire apparaître.");
        else if (done < anchors.Count)
            SetStatus($"Activité chargée : « {last} ». Ancres reconnues : {done}/{anchors.Count}.\n" +
                      "Continue d'explorer pour trouver les autres.");
        else
            SetStatus($"Toutes les ancres sont reconnues ({done}/{anchors.Count}). Bon jeu !");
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
        bool showMarkers = Phase == AppPhase.Calage || (Phase == AppPhase.Jeu && showMarkersInGame);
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
        UnloadActivity(slot);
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
                return "Authentification refusée : vérifier le client OAuth Android (package + SHA-1), " +
                       "l'API ARCore sur Google Cloud et le keystore utilisé pour signer l'APK.";
            case CloudAnchorState.ErrorResolvingCloudIdNotFound:
                return "ID introuvable ou expiré : refais le Calage de cette ancre.";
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
