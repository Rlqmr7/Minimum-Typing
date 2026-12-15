using UnityEngine;

[RequireComponent(typeof(Collider))]
public class FanZone : MonoBehaviour
{
    [Header("風の基本設定")]
    [Tooltip("風の吹き出し口（未指定ならこのオブジェクトの位置）")]
    public Transform fanOrigin;

    [Tooltip("風の吹く方向（ローカル基準なら transform.forward などを自動使用）")]
    public bool useObjectForward = true;
    public Vector3 customWindDirection = Vector3.forward;

    [Header("風力と距離減衰")]
    [Tooltip("吹き出し口付近での最大風速")]
    public float maxWindSpeed = 7f;

    [Tooltip("吹き出し口すぐ近く（至近距離）で許容する風速の上限（0以下なら制限なし）")]
    public float maxCloseWindSpeed = 4f;

    [Tooltip("吹き出し口からこの距離以内を『至近距離』として扱う（m）")]
    public float nearOriginDistance = 1.2f;

    [Tooltip("至近距離内での風力倍率（0〜1：吹き出し口すぐで強すぎるのを抑える）")]
    [Range(0f, 1f)]
    public float nearOriginMultiplier = 0.3f;

    [Tooltip("風が届く最大距離")]
    public float maxDistance = 7f;

    [Tooltip("横軸: 距離割合(0=至近距離, 1=最大距離) / 縦軸: 風力の強さ割合")]
    public AnimationCurve falloffCurve = new AnimationCurve(
        new Keyframe(0f, 0.3f),
        new Keyframe(0.5f, 0.8f),
        new Keyframe(1f, 0.1f)
    );

    [Header("稼働状態")]
    [SerializeField] private bool isFanActive = true;
    public bool IsFanActive => isFanActive;

    [Header("ビジュアル（任意）")]
    public ParticleSystem windParticles;
    [Tooltip("消したいエフェクトのルートGameObject（VFX Graphや別オブジェクトもまとめて非表示にする場合）")]
    public GameObject windEffectRoot;
    [Tooltip("OFF時にエフェクトのGameObjectごと非表示にするか")]
    public bool hideParticlesObjectOnOff = true;
    public Transform fanBlades;
    public float bladeRotateSpeed = 720f;

    private void Awake()
    {
        Collider col = GetComponent<Collider>();
        col.isTrigger = true;

        if (fanOrigin == null)
        {
            fanOrigin = transform;
        }

        if (windEffectRoot == null && windParticles != null)
        {
            windEffectRoot = windParticles.gameObject;
        }

        ApplyVisualState();
    }

    private void Update()
    {
        if (isFanActive && fanBlades != null)
        {
            fanBlades.Rotate(Vector3.forward, bladeRotateSpeed * Time.deltaTime, Space.Self);
        }
    }

    public void SetFanActive(bool active)
    {
        isFanActive = active;
        Debug.Log($"[FanZone] SetFanActive({active}) on {name}");
        ApplyVisualState();
    }

    public void TurnOff()
    {
        Debug.Log($"[FanZone] TurnOff() called on {name}");
        SetFanActive(false);
    }

    public void TurnOn()
    {
        Debug.Log($"[FanZone] TurnOn() called on {name}");
        SetFanActive(true);
    }

    public void ToggleFan()
    {
        Debug.Log($"[FanZone] ToggleFan() called on {name}");
        SetFanActive(!isFanActive);
    }

    private void ApplyVisualState()
    {
        GameObject targetRoot = windEffectRoot != null
            ? windEffectRoot
            : (windParticles != null ? windParticles.gameObject : null);

        if (windParticles != null)
        {
            ParticleSystem[] systems = windParticles.GetComponentsInChildren<ParticleSystem>(true);

            if (isFanActive)
            {
                if (hideParticlesObjectOnOff && targetRoot != null && !targetRoot.activeSelf)
                {
                    targetRoot.SetActive(true);
                }

                foreach (var ps in systems)
                {
                    if (ps != null)
                    {
                        ps.Clear(false);
                        ps.Play(false);
                    }
                }
                windParticles.Play(true);
            }
            else
            {
                foreach (var ps in systems)
                {
                    if (ps != null)
                    {
                        ps.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                    }
                }
                windParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

                if (hideParticlesObjectOnOff && targetRoot != null)
                {
                    targetRoot.SetActive(false);
                }
            }
        }
        else if (targetRoot != null && hideParticlesObjectOnOff)
        {
            targetRoot.SetActive(isFanActive);
        }
    }

    private void OnTriggerStay(Collider other)
    {
        if (!isFanActive) return;

        PlayerController player = other.GetComponent<PlayerController>();
        if (player == null)
        {
            player = other.GetComponentInParent<PlayerController>();
        }

        if (player != null)
        {
            Vector3 windVel = CalculateWindVelocity(player.transform.position);
            player.AddExternalWind(windVel);
        }
    }

    public Vector3 CalculateWindVelocity(Vector3 targetPos)
    {
        if (!isFanActive) return Vector3.zero;

        Vector3 dir = useObjectForward ? fanOrigin.forward : customWindDirection.normalized;
        Vector3 toTarget = targetPos - fanOrigin.position;

        float distanceAlongWind = Vector3.Dot(toTarget, dir);

        if (distanceAlongWind < 0f || distanceAlongWind > maxDistance || maxDistance <= 0.0001f)
        {
            return Vector3.zero;
        }

        float normalizedDist = Mathf.Clamp01(distanceAlongWind / maxDistance);
        float strengthMultiplier = Mathf.Max(0f, falloffCurve.Evaluate(normalizedDist));
        float speed = maxWindSpeed * strengthMultiplier;

        if (nearOriginDistance > 0f && distanceAlongWind < nearOriginDistance)
        {
            float t = Mathf.Clamp01(distanceAlongWind / nearOriginDistance);
            float closeFactor = Mathf.Lerp(nearOriginMultiplier, 1f, t);
            speed *= closeFactor;
        }

        if (maxCloseWindSpeed > 0f && nearOriginDistance > 0f && distanceAlongWind < nearOriginDistance)
        {
            speed = Mathf.Min(speed, maxCloseWindSpeed);
        }

        return dir * speed;
    }

    public Vector3 GetWindVelocityAt(Vector3 worldPos)
    {
        return CalculateWindVelocity(worldPos);
    }

    public float GetWindSpeedAt(Vector3 worldPos)
    {
        return CalculateWindVelocity(worldPos).magnitude;
    }

    private void OnDrawGizmosSelected()
    {
        Transform origin = fanOrigin != null ? fanOrigin : transform;
        Vector3 dir = useObjectForward ? origin.forward : customWindDirection.normalized;

        Gizmos.color = Color.cyan;
        Gizmos.DrawLine(origin.position, origin.position + dir * maxDistance);
        Gizmos.DrawWireSphere(origin.position, 0.25f);
        Gizmos.DrawWireSphere(origin.position + dir * maxDistance, 0.15f);

        if (nearOriginDistance > 0f)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(origin.position + dir * Mathf.Min(nearOriginDistance, maxDistance), 0.2f);
        }
    }
}