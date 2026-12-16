using System.Collections;
using UnityEngine;

public class HandFanOnGimmick : MonoBehaviour
{
    public enum HandState
    {
        Idle,
        MovingToButton,
        PressingButton,
        Retreating
    }

    [Header("連携対象")]
    [Tooltip("ONにしたい扇風機")]
    public FanZone targetFan;
    [Tooltip("押す対象のボタン（未指定なら buttonPressTarget を使用）")]
    public FanPhysicalButton targetButton;
    [Tooltip("手が向かうボタンの押し位置（未指定なら targetButton の位置）")]
    public Transform buttonPressTarget;
    [Tooltip("待機・退避位置（未指定なら開始時の初期位置）")]
    public Transform homeTransform;

    [Header("手の見た目・指先判定")]
    [Tooltip("抽選成功時に表示する手のモデルルート（未指定ならこのオブジェクト自身）")]
    public GameObject handVisualRoot;
    [Tooltip("指先に配置した空オブジェクト（座標到達判定の基準）")]
    public Transform fingertipTransform;
    [Tooltip("指先が押し位置からこの距離以内になったら到達とみなす（m）")]
    public float fingertipHitRadius = 0.08f;
    [Tooltip("trueならGameObjectのActive切替、falseならRendererの有効/無効で隠蔽する")]
    public bool toggleVisualActive = true;
    [Tooltip("押下時に下げる指/手の可動部（任意）")]
    public Transform pressAnimTarget;
    public float fingerPressOffset = 0.06f;

    [Header("ランダム出現・抽選設定")]
    public float checkInterval = 3.0f;
    [Range(0f, 1f)]
    public float triggerChance = 1.0f;
    public float minCheckInterval = 2.0f;
    public float maxCheckInterval = 5.0f;
    public bool useRandomInterval = true;

    [Header("移動・押下タイミング")]
    public float moveSpeed = 10f;
    public float pressDownDuration = 0.15f;
    public float pressHoldDuration = 0.12f;
    public float retreatSpeed = 9f;

    [Header("演出（任意）")]
    public AudioSource audioSource;
    public AudioClip appearClip;
    public AudioClip pressClip;

    [Header("デバッグ")]
    public bool showDebugLogs = true;

    [SerializeField] private HandState currentState = HandState.Idle;
    public HandState CurrentState => currentState;

    private Vector3 homePosition;
    private Quaternion homeRotation;
    private Vector3 pressAnimInitialLocalPos;
    private float nextCheckTimer = 0f;
    private Coroutine actionRoutine;
    private Renderer[] cachedRenderers;

    private void Awake()
    {
        if (handVisualRoot == null)
        {
            handVisualRoot = gameObject;
        }

        cachedRenderers = handVisualRoot.GetComponentsInChildren<Renderer>(true);

        if (homeTransform != null)
        {
            homePosition = homeTransform.position;
            homeRotation = homeTransform.rotation;
        }
        else
        {
            homePosition = transform.position;
            homeRotation = transform.rotation;
        }

        if (pressAnimTarget != null)
        {
            pressAnimInitialLocalPos = pressAnimTarget.localPosition;
        }

        transform.position = homePosition;
        transform.rotation = homeRotation;
        SetHandVisible(false);
        ResetCheckTimer();
    }

    private void Update()
    {
        if (currentState != HandState.Idle)
        {
            return;
        }

        if (targetFan == null || targetFan.IsFanActive)
        {
            return;
        }

        nextCheckTimer -= Time.deltaTime;
        if (nextCheckTimer > 0f)
        {
            return;
        }

        float roll = Random.value;
        bool isSuccess = roll <= triggerChance;

        if (showDebugLogs)
        {
            Debug.Log($"[HandFanOnGimmick] 抽選 roll={roll:F2} / chance={triggerChance:F2} -> {(isSuccess ? "成功(出現)" : "失敗")}");
        }

        ResetCheckTimer();

        if (isSuccess)
        {
            StartTurnOnSequence();
        }
    }

    private void ResetCheckTimer()
    {
        if (useRandomInterval)
        {
            float minT = Mathf.Min(minCheckInterval, maxCheckInterval);
            float maxT = Mathf.Max(minCheckInterval, maxCheckInterval);
            nextCheckTimer = Random.Range(Mathf.Max(0.1f, minT), Mathf.Max(0.2f, maxT));
        }
        else
        {
            nextCheckTimer = Mathf.Max(0.1f, checkInterval);
        }
    }

    public void StartTurnOnSequence()
    {
        if (targetFan == null || targetFan.IsFanActive) return;

        if (actionRoutine != null)
        {
            StopCoroutine(actionRoutine);
        }
        actionRoutine = StartCoroutine(TurnOnRoutine());
    }

    public void CancelAndReset()
    {
        if (actionRoutine != null)
        {
            StopCoroutine(actionRoutine);
            actionRoutine = null;
        }

        if (pressAnimTarget != null)
        {
            pressAnimTarget.localPosition = pressAnimInitialLocalPos;
        }

        transform.position = homePosition;
        transform.rotation = homeRotation;
        SetHandVisible(false);
        currentState = HandState.Idle;
        ResetCheckTimer();
    }

    private Vector3 GetFingertipPosition()
    {
        return fingertipTransform != null ? fingertipTransform.position : transform.position;
    }

    private Vector3 GetTargetPressPosition()
    {
        if (buttonPressTarget != null)
        {
            return buttonPressTarget.position;
        }
        if (targetButton != null)
        {
            return targetButton.transform.position + Vector3.up * 0.15f;
        }
        return GetFingertipPosition();
    }

    private IEnumerator TurnOnRoutine()
    {
        currentState = HandState.MovingToButton;
        transform.position = homePosition;
        transform.rotation = homeRotation;
        SetHandVisible(true);

        if (audioSource != null && appearClip != null)
        {
            audioSource.PlayOneShot(appearClip);
        }

        // 1. 指先座標がボタン押し位置の半径内に入るまでルートを移動
        while (true)
        {
            if (targetFan != null && targetFan.IsFanActive)
            {
                break;
            }

            Vector3 tipPos = GetFingertipPosition();
            Vector3 goalPos = GetTargetPressPosition();
            Vector3 toGoal = goalPos - tipPos;
            float dist = toGoal.magnitude;

            if (dist <= fingertipHitRadius)
            {
                transform.position += toGoal;
                if (showDebugLogs)
                {
                    Debug.Log($"[HandFanOnGimmick] 指先がボタン位置に到達 (dist={dist:F3} <= {fingertipHitRadius:F3})");
                }
                break;
            }

            transform.position += toGoal.normalized * (moveSpeed * Time.deltaTime);

            if (toGoal.sqrMagnitude > 0.0001f)
            {
                Quaternion lookRot = Quaternion.LookRotation(toGoal.normalized, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, lookRot, 14f * Time.deltaTime);
            }

            yield return null;
        }

        // 2. 押し込み動作＆扇風機ON
        currentState = HandState.PressingButton;

        if (pressAnimTarget != null)
        {
            Vector3 downPos = pressAnimInitialLocalPos + Vector3.down * fingerPressOffset;
            float elapsed = 0f;
            while (elapsed < pressDownDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / pressDownDuration);
                pressAnimTarget.localPosition = Vector3.Lerp(pressAnimInitialLocalPos, downPos, t);
                yield return null;
            }
            pressAnimTarget.localPosition = downPos;
        }

        if (targetButton != null)
        {
            if (targetFan != null && !targetFan.IsFanActive)
            {
                targetButton.TriggerButton();
            }
        }
        else if (targetFan != null && !targetFan.IsFanActive)
        {
            targetFan.TurnOn();
        }

        if (audioSource != null && pressClip != null)
        {
            audioSource.PlayOneShot(pressClip);
        }

        if (pressHoldDuration > 0f)
        {
            yield return new WaitForSeconds(pressHoldDuration);
        }

        if (pressAnimTarget != null)
        {
            float elapsed = 0f;
            Vector3 currentLocal = pressAnimTarget.localPosition;
            while (elapsed < pressDownDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / pressDownDuration);
                pressAnimTarget.localPosition = Vector3.Lerp(currentLocal, pressAnimInitialLocalPos, t);
                yield return null;
            }
            pressAnimTarget.localPosition = pressAnimInitialLocalPos;
        }

        // 3. 退避して待機へ戻る
        currentState = HandState.Retreating;

        while (true)
        {
            Vector3 toHome = homePosition - transform.position;
            float dist = toHome.magnitude;

            if (dist <= fingertipHitRadius)
            {
                transform.position = homePosition;
                transform.rotation = homeRotation;
                break;
            }

            transform.position += toHome.normalized * (retreatSpeed * Time.deltaTime);
            yield return null;
        }

        SetHandVisible(false);
        currentState = HandState.Idle;
        ResetCheckTimer();
        actionRoutine = null;
    }

    private void SetHandVisible(bool visible)
    {
        if (toggleVisualActive)
        {
            if (handVisualRoot != null)
            {
                handVisualRoot.SetActive(visible);
            }
        }
        else if (cachedRenderers != null)
        {
            foreach (Renderer r in cachedRenderers)
            {
                if (r != null)
                {
                    r.enabled = visible;
                }
            }
        }
    }

    private void OnDrawGizmosSelected()
    {
        Vector3 tipPos = GetFingertipPosition();
        Vector3 goalPos = GetTargetPressPosition();

        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(tipPos, fingertipHitRadius);

        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(goalPos, fingertipHitRadius);
    }
}