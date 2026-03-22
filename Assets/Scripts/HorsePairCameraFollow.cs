using UnityEngine;

public class HorsePairCameraFollow : MonoBehaviour
{
    [Header("Auto Setup")]
    public bool autoResolveHorseReferences = true;

    [Header("Horse References")]
    [HideInInspector]
    public Transform leftHorse;
    [HideInInspector]
    public Transform rightHorse;

    [Header("Follow Offset")]
    public float height = 2.2f;
    public float backDistance = 5.5f;
    public float lookAhead = 6f;

    [Header("Smoothing")]
    public float positionSmoothTime = 0.12f;
    public float rotationLerpSpeed = 8f;

    [Header("Motion Feel")]
    public float maxExpectedSpeed = 8f;
    public float swayFrequency = 8f;
    public float swayAmplitude = 0.035f;
    public float verticalFrequency = 12f;
    public float verticalAmplitude = 0.018f;
    [Range(0f, 1f)] public float walkShakeMultiplier = 0.22f;
    [Range(0f, 1f)] public float runShakeMultiplier = 1f;
    [Range(0f, 1f)] public float runBlendStartSpeed01 = 0.62f;

    private Vector3 _velocity;
    private Vector3 _lastCenter;
    private bool _hasLastCenter;
    private float _shakeTime;

    private void Awake()
    {
        if (autoResolveHorseReferences)
        {
            ResolveHorseReferences();
        }
    }

    private void LateUpdate()
    {
        if ((leftHorse == null || rightHorse == null) && autoResolveHorseReferences)
        {
            ResolveHorseReferences();
        }

        if (leftHorse == null || rightHorse == null)
        {
            return;
        }

        Vector3 center = (leftHorse.position + rightHorse.position) * 0.5f;

        if (!_hasLastCenter)
        {
            _lastCenter = center;
            _hasLastCenter = true;
        }

        float speed = (center - _lastCenter).magnitude / Mathf.Max(Time.deltaTime, 0.0001f);
        float speed01 = Mathf.Clamp01(speed / Mathf.Max(maxExpectedSpeed, 0.01f));
        _lastCenter = center;

        Vector3 forward = leftHorse.forward + rightHorse.forward;
        if (forward.sqrMagnitude < 0.0001f)
        {
            forward = transform.forward;
        }
        else
        {
            forward.Normalize();
        }

        Vector3 targetPos = center - forward * backDistance + Vector3.up * height;
        Vector3 basePos = Vector3.SmoothDamp(transform.position, targetPos, ref _velocity, positionSmoothTime);

        Vector3 lookTarget = center + forward * lookAhead;
        Quaternion targetRot = Quaternion.LookRotation((lookTarget - basePos).normalized, Vector3.up);
        transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, rotationLerpSpeed * Time.deltaTime);

        _shakeTime += Time.deltaTime;
        float runBlend = Mathf.InverseLerp(runBlendStartSpeed01, 1f, speed01);
        float shakeMul = Mathf.Lerp(walkShakeMultiplier, runShakeMultiplier, runBlend);
        float sway = Mathf.Sin(_shakeTime * swayFrequency) * swayAmplitude * speed01 * shakeMul;
        float bob = Mathf.Sin(_shakeTime * verticalFrequency + 1.2f) * verticalAmplitude * speed01 * shakeMul;
        Vector3 shakeOffset = transform.right * sway + transform.up * bob;

        transform.position = basePos + shakeOffset;
    }

    private void ResolveHorseReferences()
    {
        DesktopCarriagePrototype prototype = FindObjectOfType<DesktopCarriagePrototype>();
        if (prototype != null)
        {
            if (leftHorse == null)
            {
                leftHorse = prototype.LeftHorseRoot;
            }

            if (rightHorse == null)
            {
                rightHorse = prototype.RightHorseRoot;
            }
        }

        if (leftHorse != null && rightHorse != null)
        {
            return;
        }

        Animator[] candidates = FindObjectsOfType<Animator>(true);
        if (candidates.Length < 2)
        {
            return;
        }

        System.Array.Sort(candidates, (a, b) => a.transform.position.x.CompareTo(b.transform.position.x));
        if (leftHorse == null)
        {
            leftHorse = candidates[0].transform;
        }

        if (rightHorse == null)
        {
            rightHorse = candidates[candidates.Length - 1].transform;
        }
    }
}
