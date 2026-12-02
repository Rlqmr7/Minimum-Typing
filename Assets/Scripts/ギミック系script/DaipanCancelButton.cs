using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Events;

[RequireComponent(typeof(Collider))]
public class DaipanCancelButton : MonoBehaviour
{
    [Header("連携対象")]
    [Tooltip("キャンセル対象の台パンギミック（未指定ならシーン内から自動検索）")]
    public DaipanGimmick targetDaipan;

    [Header("キャンセル条件・同時押し設定")]
    [Tooltip("台パンの警告中（IsWarningActive）のみキャンセルを受け付けるか")]
    public bool onlyDuringWarning = true;
    [Tooltip("1Pと2Pが押してから有効とみなす制限時間（秒）")]
    public float syncWindowSeconds = 1.0f;
    [Tooltip("ヒップドロップ中のみ押せるようにするか")]
    public bool requireHipDrop = true;
    [Tooltip("同じプレイヤーが連続で押したときのクールタイム（秒）")]
    public float samePlayerCooldown = 0.25f;
    [Tooltip("キャンセル成功後の再使用クールタイム（秒）")]
    public float cancelCooldown = 1.5f;

    [Header("反応確認・デバッグ設定")]
    [Tooltip("Consoleに詳細な反応ログを出すか")]
    public bool verboseDebugLog = true;
    [Tooltip("画面に状態を表示したい場合のTextMeshProUGUI（任意）")]
    public TextMeshProUGUI statusDebugText;

    [Header("見た目・演出（任意）")]
    public Transform buttonVisual;
    public float pressDepth = 0.06f;
    public float returnSpeed = 16f;
    public float bounceVelocity = 7f;

    public Renderer indicatorRenderer;
    public Color idleColor = new Color(0.7f, 0.7f, 0.7f);
    public Color waitingOnePlayerColor = new Color(1.0f, 0.85f, 0.2f);
    public Color successColor = new Color(0.2f, 1.0f, 0.6f);
    public Color blockedColor = new Color(1.0f, 0.3f, 0.3f);

    public AudioSource audioSource;
    public AudioClip singlePressClip;
    public AudioClip cancelSuccessClip;

    public UnityEvent onFirstPlayerPressed;
    public UnityEvent onCancelSucceeded;
    public UnityEvent onSyncWindowExpired;

    private float p1PressedTime = -999f;
    private float p2PressedTime = -999f;
    private float globalCooldownTimer = 0f;

    private Vector3 initialLocalPos;
    private bool isVisualPressed = false;
    private Coroutine windowCoroutine;
    private Coroutine colorFlashCoroutine;

    private void Awake()
    {
        if (targetDaipan == null)
        {
            targetDaipan = FindAnyObjectByType<DaipanGimmick>();
        }

        if (buttonVisual == null)
        {
            buttonVisual = transform;
        }
        initialLocalPos = buttonVisual.localPosition;

        if (audioSource == null)
        {
            audioSource = GetComponent<AudioSource>();
        }

        SetIndicatorColor(idleColor);
        SetDebugStatus("CancelButton 待機中");
    }

    private void Update()
    {
        if (globalCooldownTimer > 0f)
        {
            globalCooldownTimer -= Time.deltaTime;
        }

        Vector3 targetPos = isVisualPressed
            ? initialLocalPos + Vector3.down * pressDepth
            : initialLocalPos;

        buttonVisual.localPosition = Vector3.Lerp(
            buttonVisual.localPosition,
            targetPos,
            returnSpeed * Time.deltaTime
        );
    }

    private void OnCollisionEnter(Collision collision)
    {
        LogVerbose($"OnCollisionEnter 発生: 相手={collision.gameObject.name}, 接触点数={collision.contactCount}");
        TryHandleHit(collision.gameObject, collision, "Collision");
    }

    private void OnTriggerEnter(Collider other)
    {
        LogVerbose($"OnTriggerEnter 発生: 相手={other.gameObject.name}");
        TryHandleHit(other.gameObject, null, "Trigger");
    }

    private void TryHandleHit(GameObject hitObj, Collision collision, string sourceType)
    {
        if (globalCooldownTimer > 0f)
        {
            LogVerbose($"[{sourceType}] 全体クールタイム中（残り {globalCooldownTimer:F2}秒）のため無視");
            SetDebugStatus($"クールタイム中 ({globalCooldownTimer:F1}s)");
            return;
        }

        PlayerController player = hitObj.GetComponent<PlayerController>();
        if (player == null)
        {
            player = hitObj.GetComponentInParent<PlayerController>();
        }

        if (player == null)
        {
            LogVerbose($"[{sourceType}] PlayerController が見つからないオブジェクト: {hitObj.name}");
            return;
        }

        LogVerbose($"[{sourceType}] プレイヤー検知: {player.name} (Index={player.PlayerIndex}, IsHipDropping={player.IsHipDropping}, PosY={player.transform.position.y:F2} / ButtonY={transform.position.y:F2})");

        if (requireHipDrop)
        {
            if (!player.IsHipDropping)
            {
                LogVerbose($"[{sourceType}] requireHipDrop=true ですが {player.PlayerIndex}P はヒップドロップ中ではありません");
                SetDebugStatus($"{player.PlayerIndex}P: ヒップドロップが必要");
                return;
            }

            if (collision != null && collision.contactCount > 0)
            {
                bool hitFromAbove = false;
                for (int i = 0; i < collision.contactCount; i++)
                {
                    float ny = collision.GetContact(i).normal.y;
                    if (ny < -0.35f)
                    {
                        hitFromAbove = true;
                        break;
                    }
                }
                if (!hitFromAbove)
                {
                    LogVerbose($"[{sourceType}] 上からの踏み込み判定（normal.y < -0.35）を満たしていません");
                    SetDebugStatus($"{player.PlayerIndex}P: 上から踏めていない");
                    return;
                }
            }
        }

        RegisterPlayerPress(player);
    }

    public void RegisterPlayerPress(PlayerController player)
    {
        if (player == null)
        {
            LogVerbose("RegisterPlayerPress: player が null");
            return;
        }

        if (globalCooldownTimer > 0f)
        {
            LogVerbose($"RegisterPlayerPress: クールタイム中（残り {globalCooldownTimer:F2}秒）");
            return;
        }

        bool warningActive = (targetDaipan != null && targetDaipan.IsWarningActive);
        if (onlyDuringWarning && !warningActive)
        {
            LogVerbose($"[CancelButton] 反応したが「警告中ではない（IsWarningActive=false）」ためキャンセル不可（{player.PlayerIndex}P）");
            SetDebugStatus($"{player.PlayerIndex}P反応: 警告中ではない");
            FlashColor(blockedColor, 0.25f);
            return;
        }

        int idx = player.PlayerIndex;
        if (idx != 1 && idx != 2)
        {
            LogVerbose($"[CancelButton] 不正な PlayerIndex={idx} のため無視");
            return;
        }

        float now = Time.time;

        if (idx == 1)
        {
            if (now - p1PressedTime < samePlayerCooldown)
            {
                LogVerbose("[CancelButton] 1P 連打クールタイム中のため無視");
                return;
            }
            p1PressedTime = now;
        }
        else if (idx == 2)
        {
            if (now - p2PressedTime < samePlayerCooldown)
            {
                LogVerbose("[CancelButton] 2P 連打クールタイム中のため無視");
                return;
            }
            p2PressedTime = now;
        }

        // ヒップドロップ終了＆軽いバウンス
        if (player.IsHipDropping)
        {
            player.EndHipDrop();
        }
        if (bounceVelocity > 0f)
        {
            Rigidbody rb = player.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.linearVelocity = new Vector3(rb.linearVelocity.x, bounceVelocity, rb.linearVelocity.z);
            }
        }

        PlayButtonPressAnim();

        bool p1Recent = (p1PressedTime > 0f) && ((now - p1PressedTime) <= syncWindowSeconds);
        bool p2Recent = (p2PressedTime > 0f) && ((now - p2PressedTime) <= syncWindowSeconds);
        float diff = Mathf.Abs(p1PressedTime - p2PressedTime);

        if (p1Recent && p2Recent && diff <= syncWindowSeconds)
        {
            // 成功！1秒以内に1P・2Pが揃った
            p1PressedTime = -999f;
            p2PressedTime = -999f;
            globalCooldownTimer = cancelCooldown;

            if (windowCoroutine != null)
            {
                StopCoroutine(windowCoroutine);
                windowCoroutine = null;
            }

            if (audioSource != null && cancelSuccessClip != null)
            {
                audioSource.PlayOneShot(cancelSuccessClip);
            }

            if (targetDaipan != null)
            {
                targetDaipan.CancelCurrentDaipan();
            }
            else
            {
                Debug.LogWarning("[CancelButton] targetDaipan が未設定です！");
            }

            onCancelSucceeded?.Invoke();
            FlashColor(successColor, 0.5f);
            SetDebugStatus($"成功！差 {diff:F2}s 以内でキャンセル");
            Debug.Log($"<color=green>[CancelButton] {idx}P が押して 1P/2P 成立（差 {diff:F2}秒）→ 台パンキャンセル実行！</color>");
        }
        else
        {
            // 片方だけが押した状態（残り時間内に相方が押せば成功）
            if (audioSource != null && singlePressClip != null)
            {
                audioSource.PlayOneShot(singlePressClip);
            }

            onFirstPlayerPressed?.Invoke();
            SetIndicatorColor(waitingOnePlayerColor);

            if (windowCoroutine != null)
            {
                StopCoroutine(windowCoroutine);
            }
            windowCoroutine = StartCoroutine(SyncWindowCountdown());

            string waitForWho = (idx == 1) ? "2P" : "1P";
            SetDebugStatus($"{idx}P 押下！あと {syncWindowSeconds:F1}s 以内に {waitForWho}！");
            Debug.Log($"<color=yellow>[CancelButton] {idx}P が反応！{syncWindowSeconds:F1}秒以内に {waitForWho} も押すとキャンセル成功</color>");
        }
    }

    private IEnumerator SyncWindowCountdown()
    {
        yield return new WaitForSeconds(syncWindowSeconds);
        p1PressedTime = -999f;
        p2PressedTime = -999f;
        SetIndicatorColor(idleColor);
        SetDebugStatus("時間切れ（リセット）");
        LogVerbose("[CancelButton] 1秒経過：同期ウィンドウ終了");
        onSyncWindowExpired?.Invoke();
        windowCoroutine = null;
    }

    private void PlayButtonPressAnim()
    {
        StopCoroutine(nameof(PressVisualRoutine));
        StartCoroutine(nameof(PressVisualRoutine));
    }

    private IEnumerator PressVisualRoutine()
    {
        isVisualPressed = true;
        yield return new WaitForSeconds(0.12f);
        isVisualPressed = false;
    }

    private void FlashColor(Color col, float duration)
    {
        if (colorFlashCoroutine != null)
        {
            StopCoroutine(colorFlashCoroutine);
        }
        colorFlashCoroutine = StartCoroutine(FlashColorRoutine(col, duration));
    }

    private IEnumerator FlashColorRoutine(Color col, float duration)
    {
        SetIndicatorColor(col);
        yield return new WaitForSeconds(duration);
        SetIndicatorColor(idleColor);
        colorFlashCoroutine = null;
    }

    private void SetIndicatorColor(Color col)
    {
        if (indicatorRenderer != null && indicatorRenderer.material != null)
        {
            indicatorRenderer.material.color = col;
        }
    }

    private void SetDebugStatus(string msg)
    {
        if (statusDebugText != null)
        {
            statusDebugText.text = msg;
        }
    }

    private void LogVerbose(string msg)
    {
        if (verboseDebugLog)
        {
            Debug.Log(msg);
        }
    }
}