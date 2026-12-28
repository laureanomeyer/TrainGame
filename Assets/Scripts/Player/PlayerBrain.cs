using UnityEngine.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerBrain : MonoBehaviour
{
    [Header("Mouse Controller")]
    [SerializeField] private LayerMask groundMask;

    [Header("Camera Controller")]
    [SerializeField] private Transform cameraHelper;
    [SerializeField, Range(0, 10)] private float maxCameraDistance;
    [SerializeField, Range(0f, .9f)] private float deadZone;

    [Header("Movement")]
    [SerializeField] private float speed = 5f;
    private Rigidbody rb;

    [Header("Interactions")]
    [SerializeField] private float repairCapacity;
    [SerializeField] private InteractionUIManager interactionUIManager;
    [SerializeField] private CanvasGroup interactImage;
    [SerializeField] private CanvasGroup arrowsImage;
    [SerializeField] private CanvasGroup clickImage;
    [SerializeField] public ParticleSequenceController sequenceController;

    [Header("Bullets")]
    [SerializeField] private Transform spawnPoint;
    [SerializeField] private GameObject weaponItem;
    public GameObject WeaponItem => weaponItem;

    private PlayerInventory inventory;
    private LookObjectToMouse faceMouse;
    private PlayerMovementController playerMovementController;
    private PlayerInteractions playerInteractionsController;
    private PlayerAttackController playerAttackController;
    private InputAction attackAction;
    private PlayerCameraHelper playerCameraHelper;

    private PlayerData playerDataRef;

    private bool isRepairing = false;
    [SerializeField] private bool canAttack = true;
    private bool canInteract = true;
    private bool canRepair = true;
    [SerializeField] private bool higherLevelFrozen = false;

    [Header("Footsteps")]
    [SerializeField] private AK.Wwise.Switch woodFootsteps;
    [SerializeField] private AK.Wwise.Switch metalFootsteps;
    [SerializeField] private float footstepInterval = 0.4f;
    [SerializeField] private float minFootstepSpeed = 0.1f;

    private float footstepTimer;

    public PlayerInventory Inventory => inventory;
    public PlayerMovementController MovementController => playerMovementController;
    public InteractionUIManager InteractionUIManager => interactionUIManager;
    public PlayerAttackController PlayerAttackController => playerAttackController;
    public bool IsRepairing => isRepairing;
    public bool CanRepair => canRepair;
    public bool CanInteract => canInteract;
    public bool CanAttack => canAttack;
    public bool IsUsingTurret => playerInteractionsController != null && playerInteractionsController.IsUsingTurret;
    public float Speed => speed;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();

        inventory = new PlayerInventory();
        faceMouse = new LookObjectToMouse(groundMask);
        playerMovementController = new PlayerMovementController(rb, faceMouse, transform, speed);
        playerInteractionsController = new PlayerInteractions(this, playerMovementController, faceMouse, interactionUIManager, repairCapacity);
        playerAttackController = new PlayerAttackController(spawnPoint, weaponItem, ServiceLocator.Get<BulletPool>(), this, faceMouse);
        playerCameraHelper = new PlayerCameraHelper(cameraHelper, maxCameraDistance, this.transform, deadZone);

        playerDataRef = ServiceLocator.Get<PlayerData>();

        attackAction = InputSystem.actions.FindAction("Attack");
        attackAction.performed += ActiveAttack;
        attackAction.canceled += DeactiveAttack;

        EventBus.Publish(new OnFinishPlayerInitialize());
        EventBus.Subscribe<OnSetAttackEnabledEvent>(CallSetCanAttackEvent);
        EventBus.Subscribe<OnShowInteractEvent>(ShowInteract);
        EventBus.Subscribe<OnHideInteractEvent>(CallHideInteractEvent);
        EventBus.Subscribe<OnActivateUiEvent>(HandleAttackAndMovementInUi);
        EventBus.Subscribe<OnFreezePlayerEvent>(HandleAttackAndMovementInTutorial);
        EventBus.Subscribe<OnShowArrowImage>(ShowArrowImages);
        EventBus.Subscribe<OnShowClickImage>(ShowClickImage);

        isRepairing = false;
        HideInteract();
    }
    void Start()
    {
        SetFootstepSurface();
    }

    private void SetFootstepSurface()
    {
        string sceneName = SceneManager.GetActiveScene().name;

        if (sceneName == "Shop")
            woodFootsteps.SetValue(gameObject);
        else if (sceneName == "IsInCombat")
            metalFootsteps.SetValue(gameObject);
    }

    private void OnDestroy()
    {
        playerAttackController.DestroyWeapon();

        playerInteractionsController.Cleanup();
        attackAction.performed -= ActiveAttack;
        attackAction.canceled -= DeactiveAttack;

        EventBus.Unsubscribe<OnSetAttackEnabledEvent>(CallSetCanAttackEvent);
        EventBus.Unsubscribe<OnShowInteractEvent>(ShowInteract);
        EventBus.Unsubscribe<OnHideInteractEvent>(CallHideInteractEvent);
        EventBus.Unsubscribe<OnActivateUiEvent>(HandleAttackAndMovementInUi);
        EventBus.Unsubscribe<OnFreezePlayerEvent>(HandleAttackAndMovementInTutorial);
        EventBus.Unsubscribe<OnShowArrowImage>(ShowArrowImages);
        EventBus.Unsubscribe<OnShowClickImage>(ShowClickImage);
    }

    private void Update()
    {
        playerInteractionsController.Update();

        // El arma de mano no se usa mientras est� en la torreta
        if (!isRepairing && canAttack && !IsUsingTurret) playerAttackController.Update();

        UpdateFootsteps();

        if (Keyboard.current.f8Key.wasPressedThisFrame)
        {
            playerDataRef.AddPlayerGold(100);
        }
    }

    private void FixedUpdate()
    {
        if (!isRepairing) playerMovementController.FixedUpdate();
    }
    private void UpdateFootsteps()
    {
        Vector3 horizontalVelocity = Vector3.ProjectOnPlane(
            rb.linearVelocity,
            Vector3.up
        );

        bool isMoving = horizontalVelocity.magnitude > minFootstepSpeed;

        if (!isMoving || isRepairing || IsUsingTurret)
        {
            footstepTimer = 0f;
            return;
        }

        footstepTimer += Time.deltaTime;

        if (footstepTimer >= footstepInterval)
        {
            AudioManager.Instance.Play("SFXFootsteps");
            footstepTimer = 0f;
        }
    }

    private void LateUpdate()
    {
        if (!GameManager.Instance.IsInCombat) return;

        playerCameraHelper.Update(Mouse.current.position.ReadValue());
    }

    private void OnMove(InputValue value)
    {
        if (playerMovementController != null && value != null)
            playerMovementController.SetMoveInput(value.Get<Vector2>());
        if (arrowsImage.alpha != 0f) arrowsImage.alpha = 0f;
    }

    private void OnInteract()
    {
        if (!canInteract) return;
        EventBus.Publish(new OnInteractPressedEvent());

        playerInteractionsController.OnInteract();
    }

    private void OnAdvanceStep()
    {
        EventBus.Publish(new OnAdvanceTutorialStepByClick());
    }

    public void OnSkipTutorial(InputValue value)
    {
        EventBus.Publish(new OnSkipTutorial());
    }

    private void OnSkipScene()
    {
        GameManager.Instance.SkipRun();
    }

    private void OnOpenMainMenu()
    {
        playerInteractionsController.OnOpenMainMenu();
    }

    public GameObject SpawnWeapon(GameObject weapon)
    {
        return Instantiate(weapon, spawnPoint);
    }

    public void DestroyWeapon(GameObject weapon)
    {
        Destroy(weapon);
    }

    private void OnTriggerEnter(Collider other)
    {
        playerInteractionsController.OnTriggerEnter(other);
    }

    private void OnTriggerExit(Collider other)
    {
        playerInteractionsController.OnTriggerExit(other);
    }

    public void ActiveAttack(InputAction.CallbackContext context)
    {
        if (!canAttack) return;
        playerAttackController.ActiveAttack();

        if (clickImage.alpha != 0f) clickImage.alpha = 0f;
    }

    public void DeactiveAttack(InputAction.CallbackContext context)
    {
        playerAttackController.DeactiveAttack();
    }

    /// <summary>
    /// Congela al player cuando se abre una UI
    /// </summary>
    public void HandleAttackAndMovementInUi(OnActivateUiEvent activateUIEvent)
    {
        SetCanAttack(activateUIEvent.Activated);
        SetCanMove(activateUIEvent.Activated);
    }

    /// <summary>
    /// Congela al player cuando el tutorial lo pide
    /// </summary>
    public void HandleAttackAndMovementInTutorial(OnFreezePlayerEvent ev)
    {
        SetCanMove(ev.Activated);
        canRepair = ev.Activated;
        canInteract = ev.Activated;

        higherLevelFrozen = !ev.Activated;
    }

    /// <summary>
    /// Cancela el ataque del player
    /// </summary>
    public void CallSetCanAttackEvent(OnSetAttackEnabledEvent AttackEnableEvent)
    {
        SetCanAttack(AttackEnableEvent.Can);
    }

    /// <summary>
    /// Devuelve movimiento y rotaci�n respetando el freeze del tutorial y el bloqueo de UI.
    /// </summary>
    public void TryRegainMovement()
    {
        if (higherLevelFrozen) return;

        playerMovementController.SetCanMove(true);
        playerMovementController.SetCanRotate(canAttack); // si una UI bloque� el ataque, tampoco rota
    }

    public void TryRegainMovementAfterRepairing()
    {
        SetIsRepairing(false);
        TryRegainMovement();
    }

    public void SetCanAttack(bool canAttack)
    {
        this.canAttack = canAttack;
        playerMovementController.SetCanRotate(canAttack);
    }

    private void SetCanMove(bool canMove)
    {
        playerMovementController.SetCanMove(canMove);
    }

    public void SetIsRepairing(bool isRepairing)
    {
        this.isRepairing = isRepairing;
    }

    public void ChangeWeapon(GameObject weapon)
    {
        playerAttackController.ChangeWeapon(weapon);
    }

    private void ShowInteract(OnShowInteractEvent showInteractEvent)
    {
        if (!canInteract) return;

        interactImage.alpha = 1f;
    }

    public void CallHideInteractEvent(OnHideInteractEvent hideInteractEvent)
    {
        HideInteract();
    }

    private void HideInteract()
    {
        if (!canInteract) return;

        interactImage.alpha = 0f;
    }

    private void ShowArrowImages(OnShowArrowImage ev)
    {
        if (ev.show) arrowsImage.alpha = 1f;
        else arrowsImage.alpha = 0f;
    }

    private void ShowClickImage(OnShowClickImage ev)
    {
        if (ev.show) clickImage.alpha = 1f;
        else clickImage.alpha = 0f;
    }
}