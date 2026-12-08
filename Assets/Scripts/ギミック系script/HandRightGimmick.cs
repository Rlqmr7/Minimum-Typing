using System.Collections;
using UnityEngine;
using UnityEngine.Events;

public class HandRightGimmick : MonoBehaviour
{
    public enum HandState
    {
        Hidden,
        Tracking,
        GrabbingAndCarrying,
        Holding,
        Releasing,
        Exiting
    }

    [Header("自動ループ設定")]
    [Tooltip("一定間隔で右手を自動で繰り返すか")]
    public bool autoRepeat = true;
    [Tooltip("開始してから最初の出現までの待機時間（秒）")]
    public float startDelay = 5.0f;
    [Tooltip("次の出現までの最小間隔（秒）")]
    public float minInterval = 5.0f;
    [Tooltip("次の出現までの最大間隔（秒。minと同じ値にすれば固定間隔）")]
    public float maxInterval = 5.0f;

    [Header("出現・消滅・リポップ位置設定")]
    [Tooltip("表示・非表示を切り替える対象（空ならこのGameObject自体）")]
    public GameObject handVisualTarget;
    [Tooltip("開始時に非表示にしておくか")]
    public bool hideOnStart = true;
    [Tooltip("出現してから（つかまれなかった場合）消えるまでの秒数（0以下なら自動で消さない）")]
    public float activeDuration = 5.0f;
    [Tooltip("退場・再出現時に初期配置（Awake時の位置・回転）へ戻すか")]
    public bool resetToInitialTransformOnHide = true;

    [Header("Player追跡設定（足元基準）")]
    [Tooltip("追跡を有効にするか")]
    public bool enableTracking = true;
    [Tooltip("追跡するターゲットを直接指定（空なら自動でPlayerを探す）")]
    public Transform targetOverride;
    [Tooltip("自動検索する際のTag（targetOverrideが空の時に使用）")]
    public string playerTag = "Player";
    [Tooltip("追跡する軸の指定")]
    public bool trackX = true;
    public bool trackY = true;
    public bool trackZ = true;
    [Tooltip("Playerの足元（Transform位置）基準のオフセット")]
    public Vector3 targetOffset = new Vector3(0f, -1.5f, 0f);
    [Tooltip("最大移動速度（m/s）")]
    public float maxMoveSpeed = 12.0f;
    [Tooltip("追跡の追いつく速さ（大きいほどしっかり追う）")]
    public float followResponsiveness = 10.0f;
    [Tooltip("出現した瞬間にターゲット付近へスナップするか")]
    public bool snapOnAppear = false;
    [Tooltip("ターゲットの方向へ向きを合わせるか")]
    public bool lookAtTarget = true;

    [Header("空中浮遊・傾き演出")]
    [Tooltip("空中ホバリングを有効にするか")]
    public bool enableHover = true;
    [Tooltip("上下浮遊の幅（メートル）")]
    public float hoverAmplitudeY = 0.05f;
    [Tooltip("上下浮遊の速さ")]
    public float hoverFrequencyY = 2.0f;
    [Tooltip("横方向の微細な漂い幅（メートル）")]
    public float driftAmplitudeXZ = 0.03f;
    [Tooltip("横方向の微細な漂いの速さ")]
    public float driftFrequencyXZ = 1.2f;
    [Tooltip("移動速度に応じて傾ける角度（度。0にするとくるくる防止）")]
    public float tiltAngle = 5.0f;
    [Tooltip("傾きの補間速度")]
    public float tiltSmoothness = 6.0f;

    [Header("アニメーション設定")]
    public Animator handAnimator;
    [Tooltip("出現時に鳴らすTrigger名（空なら何もしない）")]
    public string appearTriggerName = "";
    [Tooltip("つかみ開始時に鳴らすTrigger名（空なら何もしない）")]
    public string grabTriggerName = "Grab";
    [Tooltip("つかみ解除・離す時に鳴らすTrigger名（空なら何もしない）")]
    public string releaseTriggerName = "Release";

    [Header("つかむ → 維持 → 離す → 消える 設定")]
    [Tooltip("つかみ攻撃を有効にするか")]
    public bool enableGrabAttack = true;
    [Tooltip("Playerの足元からこの距離以内に入ったらつかむ（0以下ならCollider接触のみ）")]
    public float grabByDistanceRadius = 1.0f;
    [Tooltip("つかんだあとに目指す空のGameObject（空ならその場で維持）")]
    public Transform carryDestination;
    [Tooltip("運び先へ移動する速度（m/s）")]
    public float carrySpeed = 5.0f;
    [Tooltip("運び先に到達したとみなす距離（m）")]
    public float arriveThreshold = 0.35f;
    [Tooltip("つかみ維持する秒数（運び先ありなら到着後の維持時間、なしなら掴み中の維持時間）")]
    public float holdDuration = 3.0f;
    [Tooltip("離してから手が消えるまでの時間（離すモーションを見せる秒数）")]
    public float exitDelayAfterRelease = 0.5f;
    [Tooltip("運び中、Player位置を強制上書きするか（めり込み防止のためOFF推奨）")]
    public bool stickPlayerToHand = false;
    [Tooltip("stickPlayerToHandがONの時のPlayer位置オフセット（手基準）")]
    public Vector3 grabbedPlayerOffset = new Vector3(0f, 0f, 0f);
    [Tooltip("再掴み防止のクールタイム（秒）")]
    public float grabCooldown = 1.5f;

    [Header("デバッグログ・ギズモ")]
    public bool debugLog = true;
    public bool drawGizmos = true;

    [Header("イベント")]
    public UnityEvent onHandAppeared;
    public UnityEvent onGrabStarted;
    public UnityEvent onGrabReleased;
    public UnityEvent onHandHidden;

    private Coroutine loopCoroutine;
    private Coroutine hideCoroutine;
    private Coroutine grabCoroutine;

    private HandState currentState = HandState.Hidden;
    private float lastGrabEndTime = -999f;

    private Transform grabbedPlayer;
    private Vector3 initialPos;
    private Quaternion initialRot;
    private Vector3 anchorPos;
    private Vector3 currentVelocity;
    private float hoverSeed;

    public HandState CurrentState => currentState;
    public bool IsHandActive => currentState != HandState.Hidden;
    public bool IsGrabbing => currentState == HandState.GrabbingAndCarrying || currentState == HandState.Holding;

    private void Awake()
    {
        hoverSeed = Random.Range(0f, 100f);
        initialPos = transform.position;
        initialRot = transform.rotation;
        anchorPos = initialPos;

        if (handAnimator == null)
        {
            handAnimator = GetComponentInChildren<Animator>();
        }

        if (hideOnStart)
        {
            SetHandVisible(false, fireEvent: false);
            currentState = HandState.Hidden;
        }
        else
        {
            SetHandVisible(true, fireEvent: false);
            currentState = HandState.Tracking;
        }
    }

    private void OnEnable()
    {
        if (autoRepeat)
        {
            StartLoop();
        }
    }

    private void OnDisable()
    {
        StopLoop();
        StopAllActionCoroutines();
        ReleaseGrabbedPlayer();
        currentState = HandState.Hidden;
        ResetTransformToInitial();
    }

    private void Update()
    {
        // つかみ維持・離す・退場中は追跡や再掴み判定を止める
        if (currentState == HandState.Hidden ||
            currentState == HandState.GrabbingAndCarrying ||
            currentState == HandState.Holding ||
            currentState == HandState.Releasing ||
            currentState == HandState.Exiting)
        {
            if (stickPlayerToHand && IsGrabbing && grabbedPlayer != null)
            {
                grabbedPlayer.position = transform.position + grabbedPlayerOffset;
            }
            return;
        }

        Transform target = enableTracking ? FindTrackTarget() : null;

        if (enableGrabAttack && currentState == HandState.Tracking && grabByDistanceRadius > 0f && target != null)
        {
            float dist = Vector3.Distance(transform.position, target.position);
            if (dist <= grabByDistanceRadius)
            {
                TryStartGrab(target.gameObject, $"足元距離判定 (dist={dist:F2})");
                return;
            }
        }

        if (!enableTracking && !enableHover) return;

        UpdateMovement(target, Time.deltaTime, snap: false);
    }

    private void StopAllActionCoroutines()
    {
        if (hideCoroutine != null)
        {
            StopCoroutine(hideCoroutine);
            hideCoroutine = null;
        }
        if (grabCoroutine != null)
        {
            StopCoroutine(grabCoroutine);
            grabCoroutine = null;
        }
    }

    public void StartLoop()
    {
        StopLoop();
        loopCoroutine = StartCoroutine(LoopCoroutine());
    }

    public void StopLoop()
    {
        if (loopCoroutine != null)
        {
            StopCoroutine(loopCoroutine);
            loopCoroutine = null;
        }
    }

    public void ShowHandNow()
    {
        StopAllActionCoroutines();
        ReleaseGrabbedPlayer();
        currentVelocity = Vector3.zero;

        if (resetToInitialTransformOnHide)
        {
            ResetTransformToInitial();
        }

        SetHandVisible(true, fireEvent: true);
        currentState = HandState.Tracking;
        if (debugLog) Debug.Log($"[{name}] 出現 -> 追跡開始");

        if (enableTracking && snapOnAppear)
        {
            Transform target = FindTrackTarget();
            if (target != null)
            {
                UpdateMovement(target, Time.deltaTime, snap: true);
            }
        }

        if (handAnimator != null && !string.IsNullOrEmpty(appearTriggerName))
        {
            handAnimator.SetTrigger(appearTriggerName);
        }

        if (activeDuration > 0f)
        {
            hideCoroutine = StartCoroutine(HideAfterDelayCoroutine(activeDuration));
        }
    }

    public void HideHandNow()
    {
        StopAllActionCoroutines();
        ReleaseGrabbedPlayer();
        currentState = HandState.Hidden;

        SetHandVisible(false, fireEvent: true);
        if (resetToInitialTransformOnHide)
        {
            ResetTransformToInitial();
        }
        if (debugLog) Debug.Log($"[{name}] 消滅");
    }

    private void ResetTransformToInitial()
    {
        transform.position = initialPos;
        transform.rotation = initialRot;
        anchorPos = initialPos;
        currentVelocity = Vector3.zero;
    }

    public void TryStartGrab(GameObject playerObj, string source = "接触")
    {
        if (!enableGrabAttack) return;
        if (currentState != HandState.Tracking) return;
        if (playerObj == null) return;
        if (Time.time - lastGrabEndTime < grabCooldown) return;

        Transform resolvedPlayer = ResolvePlayerTransform(playerObj);
        if (resolvedPlayer == null)
        {
            if (debugLog) Debug.Log($"[{name}] ({source}) [{playerObj.name}] はPlayerタグ対象外のためスキップ");
            return;
        }

        if (hideCoroutine != null)
        {
            StopCoroutine(hideCoroutine);
            hideCoroutine = null;
        }

        grabCoroutine = StartCoroutine(GrabLifecycleCoroutine(resolvedPlayer, source));
    }

    private Transform ResolvePlayerTransform(GameObject hitObj)
    {
        if (string.IsNullOrEmpty(playerTag))
        {
            return hitObj.transform;
        }

        Transform current = hitObj.transform;
        while (current != null)
        {
            if (current.CompareTag(playerTag))
            {
                return current;
            }
            current = current.parent;
        }

        return null;
    }

    /// <summary>
    /// つかむ → 維持 → 離す → 消える の一連シーケンス
    /// </summary>
    private IEnumerator GrabLifecycleCoroutine(Transform playerTransform, string source)
    {
        // 1. つかむ
        currentState = HandState.GrabbingAndCarrying;
        grabbedPlayer = playerTransform;
        currentVelocity = Vector3.zero;

        if (debugLog) Debug.Log($"[{name}] ({source}) 1.つかむ開始 -> 対象: {grabbedPlayer.name}");

        if (handAnimator != null && !string.IsNullOrEmpty(grabTriggerName))
        {
            handAnimator.ResetTrigger(releaseTriggerName);
            handAnimator.SetTrigger(grabTriggerName);
        }

        if (grabbedPlayer != null)
        {
            grabbedPlayer.gameObject.SendMessage("OnGrabbedByHand", holdDuration, SendMessageOptions.DontRequireReceiver);
        }

        onGrabStarted?.Invoke();

        // 運び先（空のオブジェクト）があればそこまでつかみながら移動
        if (carryDestination != null)
        {
            while (currentState == HandState.GrabbingAndCarrying && carryDestination != null)
            {
                float dt = Time.deltaTime;
                if (dt > 0f)
                {
                    Vector3 goal = carryDestination.position;
                    Vector3 prevPos = transform.position;
                    Vector3 nextPos = Vector3.MoveTowards(prevPos, goal, carrySpeed * dt);
                    Vector3 step = nextPos - prevPos;

                    transform.position = nextPos;
                    anchorPos = nextPos;

                    MoveGrabbedPlayerByStep(step);

                    if (Vector3.Distance(transform.position, goal) <= arriveThreshold)
                    {
                        break;
                    }
                }
                yield return null;
            }
        }

        // 2. 維持
        currentState = HandState.Holding;
        if (debugLog) Debug.Log($"[{name}] 2.つかみ維持中 ({holdDuration}秒)");

        if (holdDuration > 0f)
        {
            yield return new WaitForSeconds(holdDuration);
        }

        // 3. 離す
        currentState = HandState.Releasing;
        if (debugLog) Debug.Log($"[{name}] 3.離す");

        ReleaseGrabbedPlayer();
        lastGrabEndTime = Time.time;

        if (handAnimator != null && !string.IsNullOrEmpty(releaseTriggerName))
        {
            handAnimator.ResetTrigger(grabTriggerName);
            handAnimator.SetTrigger(releaseTriggerName);
        }

        onGrabReleased?.Invoke();

        // 4. 消える
        currentState = HandState.Exiting;
        if (exitDelayAfterRelease > 0f)
        {
            yield return new WaitForSeconds(exitDelayAfterRelease);
        }

        grabCoroutine = null;
        currentState = HandState.Hidden;
        SetHandVisible(false, fireEvent: true);
        if (resetToInitialTransformOnHide)
        {
            ResetTransformToInitial();
        }
        if (debugLog) Debug.Log($"[{name}] 4.消える");
    }

    private void MoveGrabbedPlayerByStep(Vector3 step)
    {
        if (grabbedPlayer == null || stickPlayerToHand) return;

        CharacterController cc = grabbedPlayer.GetComponent<CharacterController>();
        if (cc != null && cc.enabled)
        {
            cc.Move(step);
            return;
        }

        Rigidbody rb = grabbedPlayer.GetComponent<Rigidbody>();
        if (rb != null && !rb.isKinematic)
        {
            rb.MovePosition(rb.position + step);
            return;
        }

        grabbedPlayer.position += step;
    }

    private void ReleaseGrabbedPlayer()
    {
        if (grabbedPlayer != null)
        {
            grabbedPlayer.gameObject.SendMessage("OnReleasedFromHand", SendMessageOptions.DontRequireReceiver);
            grabbedPlayer = null;
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        TryStartGrab(other.gameObject, "OnTriggerEnter");
    }

    private void OnCollisionEnter(Collision collision)
    {
        TryStartGrab(collision.gameObject, "OnCollisionEnter");
    }

    private Transform FindTrackTarget()
    {
        if (targetOverride != null)
        {
            return targetOverride;
        }

        if (string.IsNullOrEmpty(playerTag))
        {
            return null;
        }

        GameObject[] players = GameObject.FindGameObjectsWithTag(playerTag);
        if (players == null || players.Length == 0)
        {
            return null;
        }

        Transform nearest = null;
        float bestDistSqr = float.MaxValue;
        Vector3 refPos = anchorPos;

        foreach (GameObject p in players)
        {
            if (p == null || !p.activeInHierarchy) continue;

            float distSqr = (p.transform.position - refPos).sqrMagnitude;
            if (distSqr < bestDistSqr)
            {
                bestDistSqr = distSqr;
                nearest = p.transform;
            }
        }

        return nearest;
    }

    private void UpdateMovement(Transform target, float dt, bool snap)
    {
        if (dt <= 0f) return;

        Vector3 prevAnchor = anchorPos;

        if (target != null && enableTracking)
        {
            Vector3 rawGoal = target.position + targetOffset;
            Vector3 goalAnchor = new Vector3(
                trackX ? rawGoal.x : anchorPos.x,
                trackY ? rawGoal.y : anchorPos.y,
                trackZ ? rawGoal.z : anchorPos.z
            );

            if (snap)
            {
                anchorPos = goalAnchor;
                currentVelocity = Vector3.zero;
            }
            else
            {
                Vector3 nextAnchor = Vector3.Lerp(anchorPos, goalAnchor, Mathf.Clamp01(followResponsiveness * dt));
                Vector3 delta = nextAnchor - anchorPos;

                float maxStep = maxMoveSpeed * dt;
                if (delta.magnitude > maxStep)
                {
                    delta = delta.normalized * maxStep;
                }

                anchorPos += delta;
                currentVelocity = delta / dt;
            }
        }
        else
        {
            currentVelocity = Vector3.zero;
        }

        Vector3 hoverOffset = Vector3.zero;
        if (enableHover)
        {
            float t = Time.time + hoverSeed;
            float yWave = Mathf.Sin(t * hoverFrequencyY) * hoverAmplitudeY;
            float xWave = Mathf.Sin(t * driftFrequencyXZ) * driftAmplitudeXZ;
            float zWave = Mathf.Cos(t * (driftFrequencyXZ * 0.85f)) * driftAmplitudeXZ;
            hoverOffset = new Vector3(xWave, yWave, zWave);
        }

        transform.position = anchorPos + hoverOffset;

        if (!snap && (anchorPos - prevAnchor).sqrMagnitude < 0.000001f && target == null)
        {
            currentVelocity = Vector3.zero;
        }

        UpdateRotation(target, dt);
    }

    private void UpdateRotation(Transform target, float dt)
    {
        Quaternion baseRot = transform.rotation;

        if (lookAtTarget && target != null)
        {
            Vector3 toTarget = (target.position + targetOffset) - transform.position;
            toTarget.y = 0f;
            if (toTarget.sqrMagnitude > 0.01f)
            {
                baseRot = Quaternion.LookRotation(toTarget.normalized, Vector3.up);
            }
        }

        if (tiltAngle > 0f)
        {
            Vector3 localVel = transform.InverseTransformDirection(currentVelocity);
            float pitch = Mathf.Clamp(-localVel.z * 1.5f, -tiltAngle, tiltAngle);
            float roll = Mathf.Clamp(-localVel.x * 1.5f, -tiltAngle, tiltAngle);
            Quaternion tiltRot = Quaternion.Euler(pitch, 0f, roll);
            baseRot = baseRot * tiltRot;
        }

        transform.rotation = Quaternion.Slerp(transform.rotation, baseRot, tiltSmoothness * dt);
    }

    private IEnumerator LoopCoroutine()
    {
        if (startDelay > 0f)
        {
            yield return new WaitForSeconds(startDelay);
        }

        while (true)
        {
            ShowHandNow();

            if (!autoRepeat)
            {
                break;
            }

            float minWait = Mathf.Max(0.05f, Mathf.Min(minInterval, maxInterval));
            float maxWait = Mathf.Max(minWait, Mathf.Max(minInterval, maxInterval));
            float waitTime = Random.Range(minWait, maxWait);

            yield return new WaitForSeconds(waitTime);
        }

        loopCoroutine = null;
    }

    private IEnumerator HideAfterDelayCoroutine(float delay)
    {
        yield return new WaitForSeconds(delay);
        hideCoroutine = null;
        if (currentState == HandState.Tracking)
        {
            currentState = HandState.Hidden;
            SetHandVisible(false, fireEvent: true);
            if (resetToInitialTransformOnHide)
            {
                ResetTransformToInitial();
            }
            if (debugLog) Debug.Log($"[{name}] 時間切れで消滅");
        }
    }

    private void SetHandVisible(bool visible, bool fireEvent)
    {
        bool changed = IsHandActive != visible;

        GameObject target = handVisualTarget != null ? handVisualTarget : gameObject;

        if (target == gameObject)
        {
            Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
            foreach (Renderer r in renderers)
            {
                r.enabled = visible;
            }
        }
        else
        {
            target.SetActive(visible);
        }

        if (fireEvent && changed)
        {
            if (visible)
            {
                onHandAppeared?.Invoke();
            }
            else
            {
                onHandHidden?.Invoke();
            }
        }
    }

    private void OnDrawGizmosSelected()
    {
        if (!drawGizmos) return;

        Transform target = targetOverride != null ? targetOverride : null;
        if (target == null && !string.IsNullOrEmpty(playerTag))
        {
            GameObject p = GameObject.FindGameObjectWithTag(playerTag);
            if (p != null) target = p.transform;
        }

        if (target != null)
        {
            Vector3 goal = target.position + targetOffset;
            Gizmos.color = Color.yellow;
            Gizmos.DrawLine(transform.position, goal);
            Gizmos.DrawWireSphere(goal, 0.15f);
        }

        if (carryDestination != null)
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawLine(transform.position, carryDestination.position);
            Gizmos.DrawWireSphere(carryDestination.position, arriveThreshold);
        }

        if (grabByDistanceRadius > 0f)
        {
            Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.6f);
            Gizmos.DrawWireSphere(transform.position, grabByDistanceRadius);
        }
    }
}