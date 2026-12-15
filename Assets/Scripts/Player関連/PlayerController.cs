using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(CapsuleCollider))]
[RequireComponent(typeof(PlayerInput))]
public class PlayerController : MonoBehaviour
{
    private Vector2 moveInput;
    private Rigidbody rb;
    private CapsuleCollider col;
    private PlayerInput playerInput;

    [Header("マルチプレイ識別（1=赤, 2=青）")]
    [Tooltip("1 = 赤プレイヤー, 2 = 青プレイヤー")]
    [SerializeField] private int playerIndex = 1;
    [SerializeField] private Color playerColor = new Color(1.0f, 0.25f, 0.25f);
    [Tooltip("プレイヤーカラーを反映するRenderer（任意）")]
    [SerializeField] private Renderer[] bodyRenderers;

    public int PlayerIndex => playerIndex;
    public Color PlayerColor => playerColor;

    [Header("移動設定")]
    public float moveForce = 35f;
    public float maxSpeed = 7f;
    public float dashSpeedMultiplier = 1.8f;

    [Header("キャラ選択連動（慣れてる人用＝鈍足・ガイドなし）")]
    [Tooltip("開始時にGameSetupDataから初心者/慣れてる人設定を反映するか")]
    public bool applyRoleFromGameSetup = true;
    [Tooltip("慣れてる人用（ガイドなし）のときの移動速度倍率（例: 0.75 = 75%）")]
    [Range(0.2f, 1.0f)]
    public float expertSpeedMultiplier = 0.75f;
    [Tooltip("慣れてる人用の鈍足中にデバフ色へ変えないか")]
    public bool keepNormalColorForExpert = true;

    [Header("キャラ単体デバフ設定")]
    [Tooltip("チェックを入れるとこのキャラに常時速度デバフを掛ける")]
    public bool enablePermanentDebuff = false;
    [Tooltip("常時デバフ時の移動速度倍率（例: 0.6 = 60%の速度）")]
    [Range(0.1f, 1.5f)]
    public float permanentSpeedMultiplier = 0.6f;
    [Tooltip("デバフ中にキャラの色を変えるか")]
    public bool tintOnDebuff = true;
    public Color debuffTint = new Color(0.55f, 0.35f, 0.85f);

    private float slowDebuffTimer = 0f;
    private float timedSlowMultiplier = 1f;
    private bool lastDebuffVisualState = false;

    [Header("ジャンプ・ヒップドロップ設定")]
    public float jumpForce = 8f;
    public float hipDropForce = 50f;
    [Tooltip("ジャンプ後、ヒップドロップを解禁するまでのディレイ（秒）")]
    public float hipDropStartDelay = 0.12f;
    [Tooltip("ディレイ中に押されたヒップドロップを保持する先行入力時間（秒）")]
    public float hipDropBufferTime = 0.2f;
    public float hipDropRecoveryTime = 0.5f;
    public float groundCheckDistance = 0.2f;
    public LayerMask groundLayer = ~0;
    private float recoveryTimer = 0f;
    private float jumpLockTimer = 0f;
    private float hipDropDelayTimer = 0f;
    private float hipDropBufferTimer = 0f;
    private float stunTimer = 0f;

    [Header("滞空時間調整（落下・重力強化）")]
    public float gravityMultiplier = 2.5f;

    [Header("モデル・アニメーション設定")]
    public Animator animator;
    public Transform modelTransform;
    public float turnSpeed = 12f;

    [Header("エフェクト設定")]
    public ParticleSystem dustEffect;

    [Header("デバッグ設定")]
    public bool logWindDebug = true;

    private bool isGrounded;
    private bool isHipDropping = false;
    private bool isDashing = false;
    private Vector3 externalWindVelocity = Vector3.zero;

    public bool IsHipDropping => isHipDropping;
    public bool IsRecovering => recoveryTimer > 0f;
    public bool IsGrounded => isGrounded;
    public bool IsDashing => isDashing;
    public bool IsStunned => stunTimer > 0f;
    public bool IsDebuffed => enablePermanentDebuff || slowDebuffTimer > 0f;

    private static readonly int SpeedHash = Animator.StringToHash("Speed");
    private static readonly int IsHipDroppingHash = Animator.StringToHash("IsHipDropping");
    private static readonly int IsRecoveringHash = Animator.StringToHash("IsRecovering");
    private static readonly int IsDashingHash = Animator.StringToHash("IsDashing");

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        col = GetComponent<CapsuleCollider>();
        playerInput = GetComponent<PlayerInput>();
        rb.freezeRotation = true;

        if (dustEffect == null)
        {
            dustEffect = GetComponentInChildren<ParticleSystem>();
        }

        if (animator == null)
        {
            animator = GetComponentInChildren<Animator>();
        }

        if (modelTransform == null && animator != null)
        {
            modelTransform = animator.transform;
        }

        lastDebuffVisualState = IsDebuffed;
        ApplyPlayerColor();
    }

    void Start()
    {
        if (applyRoleFromGameSetup)
        {
            ApplyRoleSettingFromGameSetup();
        }
    }

    public void ApplyRoleSettingFromGameSetup()
    {
        // true = 初心者用（ガイドあり・通常速度）
        // false = 慣れてる人用（ガイドなし・鈍足）
        bool isBeginner = true;

        if (playerIndex == 1)
        {
            isBeginner = GameSetupData.player1ShowGuide;
        }
        else if (playerIndex == 2)
        {
            isBeginner = GameSetupData.player2ShowGuide;
        }

        if (isBeginner)
        {
            enablePermanentDebuff = false;
            if (keepNormalColorForExpert)
            {
                tintOnDebuff = true;
            }
        }
        else
        {
            enablePermanentDebuff = true;
            permanentSpeedMultiplier = Mathf.Clamp(expertSpeedMultiplier, 0.2f, 1.0f);
            if (keepNormalColorForExpert)
            {
                tintOnDebuff = false;
            }
        }

        lastDebuffVisualState = IsDebuffed;
        ApplyPlayerColor();
    }

    public void SetPlayerIdentity(int index, Color color)
    {
        playerIndex = index;
        playerColor = color;

        if (applyRoleFromGameSetup)
        {
            ApplyRoleSettingFromGameSetup();
        }
        else
        {
            ApplyPlayerColor();
        }
    }

    private void ApplyPlayerColor()
    {
        if (bodyRenderers == null) return;

        Color targetColor = (tintOnDebuff && IsDebuffed) ? debuffTint : playerColor;

        foreach (var rend in bodyRenderers)
        {
            if (rend != null && rend.material != null)
            {
                rend.material.color = targetColor;
            }
        }
    }

    /// <summary>
    /// キャラ単体の常時デバフをスクリプトから切り替える
    /// </summary>
    public void SetPermanentDebuff(bool enabled, float multiplier = -1f)
    {
        enablePermanentDebuff = enabled;
        if (multiplier > 0f)
        {
            permanentSpeedMultiplier = Mathf.Clamp(multiplier, 0.1f, 1.5f);
        }
        RefreshDebuffVisual();
    }

    /// <summary>
    /// 時間制限つきの速度低下デバフをキャラに直接掛ける
    /// </summary>
    public void ApplyTimedSlowDebuff(float duration, float speedMultiplier = 0.6f)
    {
        if (duration <= 0f) return;

        float mult = Mathf.Clamp(speedMultiplier, 0.1f, 1.5f);
        timedSlowMultiplier = (slowDebuffTimer > 0f) ? Mathf.Min(timedSlowMultiplier, mult) : mult;
        slowDebuffTimer = Mathf.Max(slowDebuffTimer, duration);
        RefreshDebuffVisual();
    }

    public void ClearDebuffs()
    {
        enablePermanentDebuff = false;
        slowDebuffTimer = 0f;
        timedSlowMultiplier = 1f;
        RefreshDebuffVisual();
    }

    private void RefreshDebuffVisual()
    {
        bool current = IsDebuffed;
        if (current != lastDebuffVisualState)
        {
            lastDebuffVisualState = current;
            ApplyPlayerColor();
        }
    }

    public void OnMove(InputValue value)
    {
        Vector2 rawInput = value.Get<Vector2>();
        moveInput = rawInput.magnitude < 0.05f ? Vector2.zero : rawInput;
    }

    public void OnJump(InputValue value)
    {
        if (!value.isPressed || recoveryTimer > 0f || stunTimer > 0f) return;

        if (isGrounded && !isHipDropping && jumpLockTimer <= 0f)
        {
            isGrounded = false;
            jumpLockTimer = 0.15f;
            hipDropDelayTimer = hipDropStartDelay;
            hipDropBufferTimer = 0f;

            Vector3 vel = rb.linearVelocity;
            vel.y = 0f;
            rb.linearVelocity = vel;

            rb.AddForce(Vector3.up * jumpForce, ForceMode.Impulse);
        }
    }

    public void OnHipDrop(InputValue value)
    {
        if (!value.isPressed || recoveryTimer > 0f || stunTimer > 0f) return;

        if (isGrounded || isHipDropping) return;

        // 解禁ディレイ中なら先行入力バッファに保存して待機
        if (hipDropDelayTimer > 0f)
        {
            hipDropBufferTimer = hipDropBufferTime;
            return;
        }

        StartHipDrop();
    }

    public void OnDash(InputValue value)
    {
    }

    public void AddExternalWind(Vector3 windVelocity)
    {
        externalWindVelocity += windVelocity;
        if (rb != null && windVelocity.sqrMagnitude > 0.0001f)
        {
            rb.WakeUp();
        }
    }

    void Update()
    {
        if (!GameStartCountdown.IsGameplayActive)
        {
            UpdateModelRotationAndAnimation();
            return;
        }

        if (stunTimer > 0f)
        {
            stunTimer -= Time.deltaTime;
        }

        if (recoveryTimer > 0f)
        {
            recoveryTimer -= Time.deltaTime;
        }

        if (jumpLockTimer > 0f)
        {
            jumpLockTimer -= Time.deltaTime;
        }

        if (hipDropBufferTimer > 0f)
        {
            hipDropBufferTimer -= Time.deltaTime;
        }

        if (hipDropDelayTimer > 0f)
        {
            hipDropDelayTimer -= Time.deltaTime;
            if (hipDropDelayTimer < 0f)
            {
                hipDropDelayTimer = 0f;
            }
        }

        // ディレイが明けた瞬間に先行入力が残っていれば自動発動
        if (hipDropDelayTimer <= 0f && hipDropBufferTimer > 0f && recoveryTimer <= 0f && stunTimer <= 0f)
        {
            if (!isGrounded && !isHipDropping)
            {
                hipDropBufferTimer = 0f;
                StartHipDrop();
            }
        }

        if (slowDebuffTimer > 0f)
        {
            slowDebuffTimer -= Time.deltaTime;
            if (slowDebuffTimer <= 0f)
            {
                slowDebuffTimer = 0f;
                timedSlowMultiplier = 1f;
            }
        }

        RefreshDebuffVisual();
        CheckGrounded();

        if (isGrounded)
        {
            hipDropBufferTimer = 0f;
        }

        UpdateModelRotationAndAnimation();
    }

    private void CheckGrounded()
    {
        if (jumpLockTimer > 0f)
        {
            isGrounded = false;
            Debug.DrawRay(GetGroundRayOrigin(), Vector3.down * (groundCheckDistance + 0.05f), Color.blue);
            return;
        }

        Vector3 origin = GetGroundRayOrigin();
        float rayLength = groundCheckDistance + 0.05f;
        isGrounded = Physics.Raycast(origin, Vector3.down, rayLength, groundLayer, QueryTriggerInteraction.Ignore);

        Debug.DrawRay(origin, Vector3.down * rayLength, isGrounded ? Color.red : Color.blue);
    }

    private Vector3 GetGroundRayOrigin()
    {
        if (col == null) return transform.position + Vector3.up * 0.05f;

        return new Vector3(
            col.bounds.center.x,
            col.bounds.min.y + 0.05f,
            col.bounds.center.z
        );
    }

    void FixedUpdate()
    {
        if (!GameStartCountdown.IsGameplayActive)
        {
            isDashing = false;
            externalWindVelocity = Vector3.zero;
            if (rb != null)
            {
                rb.linearVelocity = new Vector3(0f, rb.linearVelocity.y, 0f);
            }
            return;
        }

        if (!isGrounded && !isHipDropping)
        {
            rb.AddForce(Physics.gravity * (gravityMultiplier - 1f), ForceMode.Acceleration);
        }

        if (isHipDropping || recoveryTimer > 0f || stunTimer > 0f)
        {
            isDashing = false;
            externalWindVelocity = Vector3.zero;
            return;
        }

        isDashing = false;
        if (playerInput.devices.Count > 0 && playerInput.devices[0] is Gamepad pad)
        {
            isDashing = pad.rightShoulder.isPressed;
        }
        else if (Keyboard.current != null)
        {
            isDashing = Keyboard.current.shiftKey.isPressed;
        }

        float debuffMult = 1f;
        if (enablePermanentDebuff) debuffMult *= permanentSpeedMultiplier;
        if (slowDebuffTimer > 0f) debuffMult *= timedSlowMultiplier;

        float currentMaxSpeed = maxSpeed * debuffMult * (isDashing ? dashSpeedMultiplier : 1f);

        Vector3 inputVelocity = new Vector3(moveInput.x * currentMaxSpeed, 0f, moveInput.y * currentMaxSpeed);
        Vector3 targetVelocity = inputVelocity + new Vector3(externalWindVelocity.x, 0f, externalWindVelocity.z);

        if (logWindDebug && externalWindVelocity.sqrMagnitude > 0.01f)
        {
            Debug.Log($"[{name} 風受信] wind={externalWindVelocity}, targetVel={targetVelocity}, currentVel={rb.linearVelocity}");
        }

        Vector3 velocityChange = targetVelocity - rb.linearVelocity;
        velocityChange.y = 0f;

        rb.AddForce(velocityChange, ForceMode.VelocityChange);

        if (externalWindVelocity.y > 0.01f)
        {
            rb.AddForce(Vector3.up * externalWindVelocity.y, ForceMode.Acceleration);
        }

        externalWindVelocity = Vector3.zero;
    }

    private void UpdateModelRotationAndAnimation()
    {
        Vector3 horizontalVel = new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z);
        float speed = horizontalVel.magnitude;

        if (speed > 0.1f && !isHipDropping && recoveryTimer <= 0f && stunTimer <= 0f && modelTransform != null)
        {
            Quaternion targetRot = Quaternion.LookRotation(horizontalVel.normalized, Vector3.up);
            modelTransform.rotation = Quaternion.Slerp(modelTransform.rotation, targetRot, turnSpeed * Time.deltaTime);
        }

        if (animator != null)
        {
            animator.SetFloat(SpeedHash, speed);
            animator.SetBool(IsHipDroppingHash, isHipDropping);
            animator.SetBool(IsRecoveringHash, recoveryTimer > 0f);
            animator.SetBool(IsDashingHash, isDashing && speed > 0.1f && isGrounded);
        }
    }

    void StartHipDrop()
    {
        isHipDropping = true;
        isDashing = false;
        recoveryTimer = 0f;
        hipDropBufferTimer = 0f;

        Vector3 vel = rb.linearVelocity;
        vel.y = 0f;
        rb.linearVelocity = vel;

        rb.AddForce(Vector3.down * hipDropForce, ForceMode.Impulse);
    }

    public void StartStun(float duration)
    {
        if (duration <= 0f) return;

        stunTimer = Mathf.Max(stunTimer, duration);
        isHipDropping = false;
        isDashing = false;
        hipDropBufferTimer = 0f;
        externalWindVelocity = Vector3.zero;

        Vector3 vel = rb.linearVelocity;
        vel.x = 0f;
        vel.z = 0f;
        rb.linearVelocity = vel;
    }

    public void EndHipDrop()
    {
        if (isHipDropping)
        {
            EndHipDropProcess();
        }
    }

    private void EndHipDropProcess()
    {
        isHipDropping = false;
        recoveryTimer = hipDropRecoveryTime;

        if (dustEffect != null)
        {
            dustEffect.Play();
        }
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (isHipDropping && collision.gameObject.GetComponent<PhysicalKey>() == null)
        {
            EndHipDropProcess();
        }
    }
}