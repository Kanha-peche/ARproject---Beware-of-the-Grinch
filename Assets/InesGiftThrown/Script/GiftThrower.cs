using UnityEngine;
using TMPro;
using System.Net;

using UnityEngine.UIElements;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class GiftThrower : MonoBehaviour
{
    [Header("References")]
    public Transform arCamera;// CLA camera
    public GameObject giftPrefab;//  Gift Prefab 
    public TMP_Text scoreText;// score (ancien canvas, peut rester vide)
    public GiftTossUI ui;     // menus : tutoriel, HUD, victoire, game over

    [Header("Spawn Settings")]
    public float spawnDistance = 0.7f;// distance de la camera du cube
    public float spawnHeightOffset = -0.15f; // distance en hauteur du cube
    public float respawnDelay = 1.0f; // delay de apparition 

    [Header("Throw Settings")]
    public float minSwipeDistance = 40f;     // sensibilité du glissement
    public float forwardForce = 4.5f; // puissance vers l'avant (profondeur)
    public float upwardForce = 3.5f; // puissance vers le haut
    public float sidewaysSensitivity = 3.0f; // puissance sur les coté 

    private GameObject currentGift; //stocker cube
    private Camera cachedCamera;//garde en mémoire la caméra
    private Vector2 startTouchPos;// coordonné du touché 
    private bool isHoldingGift = false;//confirme si le joueur tient le cube
    private int score = 0; // score
    public int targetScore = 5;      // Le nombre X de cadeaux à mettre 
    [Header("Toucher le sac")]
    public float tapCooldown = 0.5f; // delai minimum entre deux points obtenus en touchant le sac
    private float lastTapTime = -10f;
    private bool gameActive = false; // vrai seulement pendant la partie

    private bool isGameOver = false; // Verrou pour arrêter le jeu à la victoire

    void OnEnable()
    {
        if (ui == null) return;
        ui.defaultTargetGifts = targetScore;
        ui.PlayRequested += StartGame;   // bouton JOUER
        ui.RetryRequested += StartGame;  // bouton REESSAYER
        ui.TimeUp += EndGame;            // chrono a zero
    }

    void OnDisable()
    {
        if (ui == null) return;
        ui.PlayRequested -= StartGame;
        ui.RetryRequested -= StartGame;
        ui.TimeUp -= EndGame;
    }

    void Start()
    {
        Debug.Log("[GiftThrower] 1. Game started: " + gameObject.name);

        if (arCamera == null && Camera.main != null)    // Sécurité : récupère automatiquement la Main Camera si le champ est vide
            arCamera = Camera.main.transform;

        if (arCamera == null)
        {
            Debug.LogError("[GiftThrower] ERROR: No Camera ");
            return;
        }

        cachedCamera = arCamera.GetComponent<Camera>(); // Obligatoire : prépare la caméra
        Debug.Log("[GiftThrower] 2. Camera ready: " + arCamera.name);

        UpdateScoreUI(); //affiche le score à 0 
                         //SpawnGift(); // crée le 1er cube

    }

    void Update()
    {
        if (!gameActive || isGameOver || cachedCamera == null) return; // pas de partie en cours

        if (currentGift != null) currentGift.transform.rotation = Quaternion.Euler(0f, arCamera.eulerAngles.y, 0f) * giftPrefab.transform.rotation;

        if (GetPointerDown(out Vector2 downPos)) // detecte le toucher
        {
            if (UITouch.IsOverButton(downPos)) return; // appui sur un bouton du menu

            bool grabbed = false;

            if (currentGift != null)
            {
                // position du cadeau sur l'ecran (sans utiliser les colliders)
                Vector3 giftScreen = cachedCamera.WorldToScreenPoint(currentGift.transform.position);
                float distance = Vector2.Distance(downPos, giftScreen);
                Debug.Log("[GiftThrower] Appui a " + distance.ToString("F0") + " px du cadeau");

                if (giftScreen.z > 0 && distance < Screen.height * 0.15f) // assez pres du cadeau
                {
                    startTouchPos = downPos;
                    isHoldingGift = true;
                    grabbed = true;
                    Debug.Log("[GiftThrower] Cube grabbed! Drag upward and release to throw.");
                }
            }

            if (!grabbed) TryTapBag(downPos); // sinon, on regarde si le joueur touche le sac
        }

        if (isHoldingGift && GetPointerUp(out Vector2 upPos))//active si il tient bien le cube et lle lance
        {
            Vector2 swipeDelta = upPos - startTouchPos; //calcule le déplacement

            if (swipeDelta.y >= minSwipeDistance) // verifie si il le lance bien haut 
            {
                ThrowGift(swipeDelta); // lance le cube
            }
            else
            {
                Debug.Log("[GiftThrower] Drag too short (" + swipeDelta.y.ToString("F0") + " px). Drag further upward!");
            }

            isHoldingGift = false; //on remet en false apres lancer pour repartir sur une boucle
        }
    }

    private void TryTapBag(Vector2 screenPos)
    {
        if (Time.time - lastTapTime < tapCooldown) return;

        Ray ray = cachedCamera.ScreenPointToRay(screenPos);
        foreach (RaycastHit hit in Physics.RaycastAll(ray, 10f))
        {
            if (hit.collider.CompareTag("Ground")) continue; // le sol invisible ne compte pas

            BagFeedback bag = hit.collider.transform.root.GetComponentInChildren<BagFeedback>();
            if (bag != null)
            {
                lastTapTime = Time.time;
                Debug.Log("[GiftThrower] Sac touche : +1");
                AddScore(1);
                bag.Play();
                return;
            }
        }
    }

    public void SpawnGift()
    {
        if (isGameOver) return;//annuler apparition du cube
        gameActive = true;
        if (giftPrefab == null || arCamera == null) //  vérifier que le Prefab et la caméra sont assignés
        {
            Debug.LogError("[GiftThrower] ERROR: Gift Prefab or Camera is missing!");
            return;
        }

        //  pour que le cube apparaisse au bon endroit malgres que l'on bouge
        Vector3 spawnPos = arCamera.position // point de depart de la camera
                         + (arCamera.forward * spawnDistance) //??
                         + (arCamera.up * spawnHeightOffset);//on décale pour que le cube soit placé vers le bas de l'ecran 

        //Apparition du cube > attacher à la caméra
        currentGift = Instantiate(giftPrefab, spawnPos, arCamera.rotation, arCamera); // giftPrefab : Quoi créer /spawnPos: Où placer.  arCamera.rotation : Quel sens l'orienter / arCamera(4e paramètre) : Qui parent = le cube reste devant écran même si on bouges
        Debug.Log("[GiftThrower] 3. Cube spawned: " + currentGift.name + " at " + currentGift.transform.position);

        // Bloquer la gravité >  cube attend d'être lancé
        Rigidbody rb = currentGift.GetComponent<Rigidbody>();
        if (rb != null) rb.isKinematic = true; //fige le cube

        // adresse de ce script au cube pour  compter +1
        GiftCollision collisionScript = currentGift.GetComponent<GiftCollision>(); //recupere giftcollision
        if (collisionScript != null) collisionScript.manager = this;
    }

    private void ThrowGift(Vector2 swipeDelta)
    {
        currentGift.transform.SetParent(null); // le cube devient independant et le detache de la cam

        Rigidbody rb = currentGift.GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.isKinematic = false; // reactive la gravité du cube

            float swipeStrength = Mathf.Clamp(swipeDelta.y / Screen.height, 0.3f, 1.2f); //distance glissée en pixels par  hauteur totale de l'écran = pourcentage indépendant de la taille du tél
            float horizontalRatio = swipeDelta.x / Screen.width; //mesure si il a glissé vers la gauche ou droite 

            Vector3 throwDirection = (arCamera.forward * forwardForce * swipeStrength) //vers avant
                                   + (arCamera.up * upwardForce * swipeStrength)// vers le haut
                                   + (arCamera.right * horizontalRatio * sidewaysSensitivity);//droite ou gauche 

            rb.AddForce(throwDirection, ForceMode.Impulse); //envoie de la force au cube dans la direction calculé
            Debug.Log("[GiftThrower] 4. Cube thrown! Force: " + throwDirection);
        }

        if (ui != null) ui.SetSwipeHintVisible(false);
        currentGift = null; // vide la variable pour eviter de rattraper le cube en pleine lancé 
        Invoke(nameof(SpawnGift), respawnDelay); //delay de respawn
    }

    // appelee par le menu : JOUER / REESSAYER
    public void StartGame()
    {
        CancelInvoke(nameof(SpawnGift));
        if (currentGift != null) Destroy(currentGift);
        currentGift = null;
        isHoldingGift = false;

        score = 0;
        isGameOver = false;
        gameActive = true;

        if (ui != null)
        {
            ui.defaultTargetGifts = targetScore;
            ui.SetScore(0, targetScore);
            ui.SetGaugeFill(0f);
            ui.SetSwipeHintVisible(true);
        }
        UpdateScoreUI();

        Debug.Log("[GiftThrower] Partie lancee");
        SpawnGift();
    }

    // fin de partie : victoire ou temps ecoule
    public void EndGame()
    {
        isGameOver = true;
        gameActive = false;
        isHoldingGift = false;
        CancelInvoke(nameof(SpawnGift));
        if (currentGift != null) Destroy(currentGift);
        currentGift = null;
    }

    public void AddScore(int points) // point de score
    {
        if (!gameActive || isGameOver) return;

        score += points;
        UpdateScoreUI();

        if (ui != null)
        {
            ui.SetScore(score, targetScore);
            ui.SetGaugeFill((float)score / targetScore);
            ui.PlayPlusOnePopup();
        }

        Debug.Log("[GiftThrower] 5. +1 POINT! Total Score: " + score);

        if (score >= targetScore)
        {
            EndGame();
            if (scoreText != null) scoreText.text = "Victoire !";
            if (ui != null) ui.ShowVictory();
            Debug.Log("[GiftThrower] VICTOIRE !");
        }
    }

    private void UpdateScoreUI() // update sur l'ecran
    {
        if (scoreText != null)
            scoreText.text = "Score: " + score;
    }



    private bool GetPointerDown(out Vector2 position)  // Détecte le début d'un appui
    {
        position = Vector2.zero; //initialise coord
        if (Pointer.current == null || !Pointer.current.press.wasPressedThisFrame) //verifie qu'on ecran est actif et que l'appuievient de commencer
            return false; //si aucune action

        position = Pointer.current.position.ReadValue(); //si appuie on lit coor du joueur
        return true;// déclencher le tir
    }


    private bool GetPointerUp(out Vector2 position)  // Détecte le relâchement de l'appui 
    {
        position = Vector2.zero;// initialise a 0
        if (Pointer.current == null || !Pointer.current.press.wasReleasedThisFrame)//verifie qu'on ecran est actif et que le relachement a ete fait
            return false; // si aucune action

        position = Pointer.current.position.ReadValue(); //si appuie on lit les coord
        return true; //déclenche action
    }
}