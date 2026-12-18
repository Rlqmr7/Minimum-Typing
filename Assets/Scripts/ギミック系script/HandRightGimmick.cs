using System.Collections;
using UnityEngine;
using UnityEngine.Events;

public class HandRightGimmick : MonoBehaviour
{
    public enum HandState
    {
        Hidden,
        Tracking,
        CarryingToDrop,
        DroppingAndExiting
    }

    [Header("自動ループ設定")]
    public bool autoRepeat = true;
    public float startDelay = 5.0f;
    public float minInterval = 5.0f;
    public float maxInterval = 5.0f;

    [Header("警告表示設定（Consoleログ + UnityEvent）")]
    [Tooltip("右手が現れる何秒前に警告を出すか（X秒前）")]
    public float warningLeadTime = 1.5f;
    [Tooltip("Consoleに出す警告メッセージ")]
    public string warningMessage = "つかみがくるよ！";
    [Tooltip("つかみ開始・消滅と同時に警告を終了するか")]
    public bool hideWarningOnImpact = true;
    [Tooltip("自動で消さない場合、警告を終わらせる秒数")]
    public float warningDisplayDuration = 1.5f;
    [Tooltip("警告が出たタイミングで呼ばれるイベント")]
    public UnityEvent onWarningTriggered;
    [Tooltip("警告が消えたタイミングで呼ばれるイベント")]
    public UnityEvent onWarningEnded;

    [Header("出現・消滅・リポップ位置設定")]
    public GameObject handVisualTarget;
    public bool hideOnStart = true;
    [Tooltip("つかまれなかった場合に自動で消えるまでの秒数（0以下なら自動で消さない）")]
    public float activeDuration = 5.0f;
    [Tooltip("退場・再出現時に初期配置へ戻すか")]
    public bool resetToInitialTransformOnHide = true;

    [Header("Player追跡設定（足元基準）")]
    public bool enableTracking = true;
    [Tooltip("出現してからPlayerの探索・追跡を開始するまでのディレイ（秒）")]
    public float searchDelay = 0.5f;
    public Transform targetOverride;
    public string playerTag = "Player";
    public bool trackX = true;
    public bool trackY = true;
    public bool trackZ = true;
    public Vector3 targetOffset = new Vector3(0f, -1.5f, 0f);
    public float maxMoveSpeed = 12.0f;
    public float followResponsiveness = 10.0f;
    public bool snapOnAppear = false;
    public bool lookAtTarget = true;

    [Header("遮蔽物（コップ等）による隠れ判定")]
    public bool enableCoverHiding = true;
    [Tooltip("隠れ判定に使うTag（コップや隠れエリアに設定）")]
    public string coverTag = "Cover";
    [Tooltip("手とPlayerの間に遮蔽物があるかRaycastAllで判定するか")]
    public bool blockByLinecast = true;
    [Tooltip("PlayerがCoverオブジェクトの近く/後ろにいるかSphere判定するか")]
    public bool blockByProximitySphere = true;
    [Tooltip("Player周辺でCoverを検知する半径（m）")]
    public float coverCheckRadius = 0.8f;
    [Tooltip("Raycast・Sphere判定の高さオフセット")]
    public Vector3 checkHeightOffset = new Vector3(0f, 0.3f, 0f);

    [Header("空中浮遊・傾き演出")]
    public bool enableHover = true;
    public float hoverAmplitudeY = 0.05f;
    public float hoverFrequencyY = 2.0f;
    public float driftAmplitudeXZ = 0.03f;
    public float driftFrequencyXZ = 1.2f;
    public float tiltAngle = 5.0f;
    public float tiltSmoothness = 6.0f;

    [Header("アニメーション設定")]
    public Animator handAnimator;
    [Tooltip("出現時に鳴らすTrigger名（空なら何もしない）")]
    public string appearTriggerName = "";
    [Tooltip("つかみ開始時に鳴らすTrigger名（空なら何もしない）")]
    public string grabTriggerName = "Grab";
    [Tooltip("Dropポイントで離す時に鳴らすTrigger名（空なら何もしない）")]
    public string releaseTriggerName = "Release";
    [Tooltip("つかみ中であることを示すBool名（使う場合のみ設定。空なら使わない）")]
    public string grabbingBoolName = "";

    [Header("つかみ → Drop運び → 即消滅 設定")]
    public bool enableGrabAttack = true;
    [Tooltip("Playerの足元からこの距離以内に入ったらつかむ（0以下ならCollider接触のみ）")]
    public float grabByDistanceRadius = 1.0f;
    [Tooltip("つかんだあとに目指すDropポイント（空のGameObject）")]
    public Transform carryDestination;
    [Tooltip("Dropポイントへ運ぶ速度（m/s）")]
    public float carrySpeed = 6.0f;
    [Tooltip("Dropポイントに到達したとみなす距離（m）")]
    public float arriveThreshold = 0.25f;
    [Tooltip("Dropポイントに落としてから消えるまでの待ち時間（0なら即消える）")]
    public float hideDelayAtDrop = 0.0f;
    [Tooltip("carryDestinationが未設定のときのみ使う維持時間（秒）")]
    public float fallbackHoldDuration = 1.5f;
    [Tooltip("運び中、Player位置を強制上書きするか（めり込み防止のため通常OFF）")]
    public bool stickPlayerToHand = false;
    public Vector3 grabbedPlayerOffset = Vector3.zero;
    [Tooltip("再掴み防止のクールタイム（秒）")]
    public float grabCooldown = 1.0f;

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
    private Coroutine warningHideCoroutine;

    private HandState currentState = HandState.Hidden;
    private float lastGrabEndTime = -999f;
    private float trackingStartTime = 0f;
    private bool loggedSearchStart = false;
    private bool wasPlayerHiddenByCover = false;
    private bool isWarningActive = false;

    private Transform grabbedPlayer;
    private Vector3 initialPos;
    private Quaternion initialRot;
    private Vector3 anchorPos;
    private Vector3 currentVelocity;
    private float hoverSeed;

    public HandState CurrentState => currentState;
    public bool IsHandActive => currentState != HandState.Hidden;
    public bool IsGrabbing => currentState == HandState.CarryingToDrop;
    public bool IsWarningActive => isWarningActive;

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

        SetGrabbingBool(false);
        EndWarningImmediate();

        if (hideOnStart)
        {
            SetHandVisible(false, fireEvent: false);
            currentState = HandState.Hidden;
        }
        else
        {
            SetHandVisible(true, fireEvent: false);
            currentState = HandState.Tracking;
            trackingStartTime = Time.time + Mathf.Max(0f, searchDelay);
            loggedSearchStart = searchDelay <= 0f;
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
        EndWarningImmediate();
        ReleaseGrabbedPlayer();
        SetGrabbingBool(false);
        currentState = HandState.Hidden;
        ResetTransformToInitial();
    }

    private void Update()
    {
        if (currentState != HandState.Tracking)
        {
            if (stickPlayerToHand && currentState == HandState.CarryingToDrop && grabbedPlayer != null)
            {
                grabbedPlayer.position = transform.position + grabbedPlayerOffset;
            }
            return;
        }

        if (Time.time < trackingStartTime)
        {
            if (enableHover)
            {
                UpdateMovement(null, Time.deltaTime, snap: false);
            }
            return;
        }

        if (!loggedSearchStart)
        {
            loggedSearchStart = true;
            if (debugLog) Debug.Log($"[{name}] Player探索開始 (delay={searchDelay:F2}s)");
        }

        Transform target = enableTracking ? FindTrackTarget() : null;

        if (target == null && enableCoverHiding)
        {
            if (!wasPlayerHiddenByCover && debugLog)
            {
                Debug.Log($"[{name}] Playerが遮蔽物（{coverTag}）に隠れたため見失い中");
            }
            wasPlayerHiddenByCover = true;
        }
        else if (target != null)
        {
            wasPlayerHiddenByCover = false;
        }

        if (enableGrabAttack && grabByDistanceRadius > 0f && target != null)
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

    private bool IsPlayerHiddenByCover(Transform player)
    {
        if (!enableCoverHiding || player == null || string.IsNullOrEmpty(coverTag))
        {
            return false;
        }

        Vector3 handPoint = transform.position + checkHeightOffset;
        Vector3 playerPoint = player.position + checkHeightOffset;

        if (blockByLinecast)
        {
            Vector3 toTarget = playerPoint - handPoint;
            float distance = toTarget.magnitude;
            if (distance > 0.0001f)
            {
                RaycastHit[] hits = Physics.RaycastAll(handPoint, toTarget / distance, distance, ~0, QueryTriggerInteraction.Collide);
                for (int i = 0; i < hits.Length; i++)
                {
                    Transform hitTransform = hits[i].transform;
                    if (hitTransform == player || hitTransform.IsChildOf(player)) continue;
                    if (hitTransform == transform || hitTransform.IsChildOf(transform)) continue;

                    if (HasTagInHierarchy(hitTransform, coverTag))
                    {
                        return true;
                    }
                }
            }
        }

        if (blockByProximitySphere && coverCheckRadius > 0f)
        {
            Collider[] colliders = Physics.OverlapSphere(playerPoint, coverCheckRadius, ~0, QueryTriggerInteraction.Collide);
            for (int i = 0; i < colliders.Length; i++)
            {
                Transform colTransform = colliders[i].transform;
                if (colTransform == player || colTransform.IsChildOf(player)) continue;
                if (colTransform == transform || colTransform.IsChildOf(transform)) continue;

                if (HasTagInHierarchy(colTransform, coverTag))
                {
                    Vector3 toCover = (colTransform.position - handPoint);
                    Vector3 toPlayer = (playerPoint - handPoint);
                    if (toPlayer.magnitude > toCover.magnitude * 0.85f && Vector3.Dot(toCover.normalized, toPlayer.normalized) > 0.3f)
                    {
                        return true;
                    }
                }
            }
        }

        return false;
    }

    private bool HasTagInHierarchy(Transform target, string tagName)
    {
        Transform current = target;
        while (current != null)
        {
            if (current.CompareTag(tagName))
            {
                return true;
            }
            current = current.parent;
        }
        return false;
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

    private void TriggerWarning()
    {
        if (warningHideCoroutine != null)
        {
            StopCoroutine(warningHideCoroutine);
            warningHideCoroutine = null;
        }

        isWarningActive = true;

        if (!string.IsNullOrEmpty(warningMessage))
        {
            Debug.Log(warningMessage);
        }

        onWarningTriggered?.Invoke();

        if (!hideWarningOnImpact && warningDisplayDuration > 0f)
        {
            warningHideCoroutine = StartCoroutine(EndWarningAfterDelayCoroutine(warningDisplayDuration));
        }
    }

    private IEnumerator EndWarningAfterDelayCoroutine(float delay)
    {
        yield return new WaitForSeconds(delay);
        EndWarningImmediate();
    }

    public void EndWarningImmediate()
    {
        if (warningHideCoroutine != null)
        {
            StopCoroutine(warningHideCoroutine);
            warningHideCoroutine = null;
        }

        if (isWarningActive)
        {
            isWarningActive = false;
            onWarningEnded?.Invoke();
        }
    }

    public void ShowHandNow()
    {
        StopAllActionCoroutines();
        ReleaseGrabbedPlayer();
        SetGrabbingBool(false);
        ResetAnimatorTriggers();
        currentVelocity = Vector3.zero;
        wasPlayerHiddenByCover = false;

        if (resetToInitialTransformOnHide)
        {
            ResetTransformToInitial();
        }

        SetHandVisible(true, fireEvent: true);
        currentState = HandState.Tracking;

        float delay = Mathf.Max(0f, searchDelay);
        trackingStartTime = Time.time + delay;
        loggedSearchStart = delay <= 0f;

        if (debugLog) Debug.Log($"[{name}] 出現 (Player探索まで {delay:F2}s 待機)");

        if (delay <= 0f && enableTracking && snapOnAppear)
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
        EndWarningImmediate();
        ReleaseGrabbedPlayer();
        SetGrabbingBool(false);
        ResetAnimatorTriggers();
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
        if (Time.time < trackingStartTime) return;
        if (playerObj == null) return;
        if (Time.time - lastGrabEndTime < grabCooldown) return;

        Transform resolvedPlayer = ResolvePlayerTransform(playerObj);
        if (resolvedPlayer == null)
        {
            if (debugLog) Debug.Log($"[{name}] ({source}) [{playerObj.name}] はPlayerタグ対象外のためスキップ");
            return;
        }

        if (IsPlayerHiddenByCover(resolvedPlayer))
        {
            if (debugLog) Debug.Log($"[{name}] ({source}) [{resolvedPlayer.name}] は遮蔽物（{coverTag}）に隠れているため掴まない");
            return;
        }

        if (hideCoroutine != null)
        {
            StopCoroutine(hideCoroutine);
            hideCoroutine = null;
        }

        grabCoroutine = StartCoroutine(GrabAndDropCoroutine(resolvedPlayer, source));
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

    private IEnumerator GrabAndDropCoroutine(Transform playerTransform, string source)
    {
        currentState = HandState.CarryingToDrop;
        grabbedPlayer = playerTransform;
        currentVelocity = Vector3.zero;

        if (hideWarningOnImpact)
        {
            EndWarningImmediate();
        }

        if (debugLog) Debug.Log($"[{name}] ({source}) つかみ開始 -> 対象: {grabbedPlayer.name}");

        if (handAnimator != null)
        {
            if (!string.IsNullOrEmpty(releaseTriggerName))
            {
                handAnimator.ResetTrigger(releaseTriggerName);
            }
            if (!string.IsNullOrEmpty(grabTriggerName))
            {
                handAnimator.SetTrigger(grabTriggerName);
            }
        }
        SetGrabbingBool(true);

        if (grabbedPlayer != null)
        {
            grabbedPlayer.gameObject.SendMessage("OnGrabbedByHand", carrySpeed, SendMessageOptions.DontRequireReceiver);
        }

        onGrabStarted?.Invoke();

        if (carryDestination != null)
        {
            if (debugLog) Debug.Log($"[{name}] Dropポイント [{carryDestination.name}] へ搬送中（到達まで離さない）");

            while (carryDestination != null)
            {
                if (grabbedPlayer == null)
                {
                    grabbedPlayer = playerTransform;
                }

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
        else if (fallbackHoldDuration > 0f)
        {
            yield return new WaitForSeconds(fallbackHoldDuration);
        }

        currentState = HandState.DroppingAndExiting;
        if (debugLog) Debug.Log($"[{name}] Dropポイント到達 -> 落として消滅");

        ReleaseGrabbedPlayer();
        lastGrabEndTime = Time.time;
        SetGrabbingBool(false);

        if (handAnimator != null)
        {
            if (!string.IsNullOrEmpty(grabTriggerName))
            {
                handAnimator.ResetTrigger(grabTriggerName);
            }
            if (!string.IsNullOrEmpty(releaseTriggerName))
            {
                if (debugLog) Debug.Log($"[{name}] Release発動! State={currentState}, Time={Time.time:F2}, Pos={transform.position}");
                handAnimator.SetTrigger(releaseTriggerName);
            }
        }

        onGrabReleased?.Invoke();

        if (hideDelayAtDrop > 0f)
        {
            yield return new WaitForSeconds(hideDelayAtDrop);
        }

        grabCoroutine = null;
        ResetAnimatorTriggers();
        currentState = HandState.Hidden;
        SetHandVisible(false, fireEvent: true);
        if (resetToInitialTransformOnHide)
        {
            ResetTransformToInitial();
        }
    }

    private void ResetAnimatorTriggers()
    {
        if (handAnimator == null) return;
        if (!string.IsNullOrEmpty(appearTriggerName)) handAnimator.ResetTrigger(appearTriggerName);
        if (!string.IsNullOrEmpty(grabTriggerName)) handAnimator.ResetTrigger(grabTriggerName);
        if (!string.IsNullOrEmpty(releaseTriggerName)) handAnimator.ResetTrigger(releaseTriggerName);
    }

    private void SetGrabbingBool(bool value)
    {
        if (handAnimator == null || string.IsNullOrEmpty(grabbingBoolName)) return;
        handAnimator.SetBool(grabbingBoolName, value);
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
        if (currentState != HandState.Tracking) return;
        if (Time.time < trackingStartTime) return;
        TryStartGrab(other.gameObject, "OnTriggerEnter");
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (currentState != HandState.Tracking) return;
        if (Time.time < trackingStartTime) return;
        TryStartGrab(collision.gameObject, "OnCollisionEnter");
    }

    private Transform FindTrackTarget()
    {
        if (targetOverride != null)
        {
            return IsPlayerHiddenByCover(targetOverride) ? null : targetOverride;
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
            if (IsPlayerHiddenByCover(p.transform)) continue;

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

    private IEnumerator WaitWithWarning(float waitSeconds)
    {
        float clampedWait = Mathf.Max(0f, waitSeconds);
        float lead = Mathf.Clamp(Mathf.Max(0f, warningLeadTime), 0f, clampedWait);
        float beforeWarning = clampedWait - lead;

        if (beforeWarning > 0f)
        {
            yield return new WaitForSeconds(beforeWarning);
        }

        if (lead > 0f)
        {
            TriggerWarning();
            yield return new WaitForSeconds(lead);
        }
    }

    private IEnumerator LoopCoroutine()
    {
        if (startDelay > 0f)
        {
            yield return StartCoroutine(WaitWithWarning(startDelay));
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

            yield return StartCoroutine(WaitWithWarning(waitTime));
        }

        loopCoroutine = null;
    }

    private IEnumerator HideAfterDelayCoroutine(float delay)
    {
        yield return new WaitForSeconds(delay);
        hideCoroutine = null;
        if (currentState == HandState.Tracking)
        {
            EndWarningImmediate();
            ResetAnimatorTriggers();
            SetGrabbingBool(false);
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

            if (enableCoverHiding && coverCheckRadius > 0f)
            {
                Gizmos.color = new Color(0.2f, 0.8f, 1f, 0.45f);
                Gizmos.DrawWireSphere(target.position + checkHeightOffset, coverCheckRadius);
            }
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