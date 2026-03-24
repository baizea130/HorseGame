using System;
using UnityEngine;

public class DesktopCarriagePrototype : MonoBehaviour
{
    [Header("Auto Setup")]
    public bool autoResolveHorseReferences = true;

    [Header("Horse Animators")]
    [HideInInspector]
    public Animator leftHorseAnimator;
    [HideInInspector]
    public Animator rightHorseAnimator;
    [HideInInspector]
    public Transform leftHorseRoot;
    [HideInInspector]
    public Transform rightHorseRoot;

    [Header("Input (Desktop)")]
    public KeyCode forwardKey = KeyCode.W;
    public KeyCode backwardKey = KeyCode.S;
    public KeyCode leftKey = KeyCode.A;
    public KeyCode rightKey = KeyCode.D;
    public KeyCode recoverLeftKey = KeyCode.Q;
    public KeyCode recoverRightKey = KeyCode.E;

    [Header("Input Response")]
    public float forwardRampUpRate = 0.9f;
    public float backwardRampUpRate = 0.9f;
    public float releaseRampDownRate = 1.2f;

    [Header("Carriage Motion")]
    public float maxForwardSpeed = 4f;
    public float maxBackwardSpeed = 3.5f;
    public float maxLateralWalkSpeed = 4f;
    public float accel = 4f;
    public float decel = 4f;
    public float turnSpeed = 40f;
    public float singleHorseSpeedFactor = 0.45f;
    public float disobedientDragFactor = 0.35f;

    [Header("Horse Stability")]
    public bool disableHorseRootMotion = true;
    public bool keepHorseLocalAnchored = true;
    public float horseSnapDistance = 0.35f;
    public float horseAnchorLerpSpeed = 10f;
    public bool calibrateHorseLocalRotation = true;
    public bool keepHorseRootRotationZero = true;
    public bool calibrateRootOnlyWhenStopped = true;
    public float rootCalibrateLerpSpeed = 12f;
    public float rootCalibrateDeadZoneDeg = 0.5f;

    [Header("Disobedient Random")]
    public float minDisobedientInterval = 3f;
    public float maxDisobedientInterval = 8f;
    [Range(0f, 1f)] public float disobedientChancePerCheck = 0.55f;

    [Header("Obstacle Reaction")]
    public bool enableObstacleTrigger = true;
    public string obstacleWaterTriggerName = "ObstacleWater";
    public string obstacleBushTriggerName = "ObstacleBush";
    public float obstacleRearSlowDuration = 0.8f;
    [Range(0.1f, 1f)] public float obstacleRearSpeedFactor = 0.6f;
    public bool enableObstacleDebugLogs = true;

    [Header("Debug")]
    public bool enableDebugLogs = true;
    public float debugLogInterval = 0.75f;

    private HorseState _left;
    private HorseState _right;
    private float _currentSpeed;
    private float _manualSteerInput;
    private bool _isLateralOnlyInput;
    private float _nextDebugLogTime;
    private Vector3 _leftAnchorLocalPos;
    private Vector3 _rightAnchorLocalPos;
    private Quaternion _leftAnchorLocalRot;
    private Quaternion _rightAnchorLocalRot;
    private bool _hasAnchors;

    private static readonly int IsRunningHash = Animator.StringToHash("IsRunning");
    private static readonly int IsDisobedientHash = Animator.StringToHash("IsDisobedient");
    private static readonly int DisobedientTypeHash = Animator.StringToHash("DisobedientType");
    private static readonly int MoveSpeedHash = Animator.StringToHash("MoveSpeed");
    private static readonly int RecoverHash = Animator.StringToHash("Recover");

    private enum DisobedientType
    {
        None = 0,
        TurnLeft = 1,
        TurnRight = 2,
        Water = 3,
        Bush = 4
    }

    [Serializable]
    private class HorseState
    {
        public Animator animator;
        public bool isRunning;
        public float moveSpeed;
        public bool isDisobedient;
        public DisobedientType disobedientType;
        public float obstacleSlowUntilTime;
        public float nextDisobedientCheckTime;
        public bool warnedNoAnimator;
        public bool warnedMissingMoveSpeed;
        public bool warnedMissingDisobedient;
        public bool warnedMissingDisobedientType;
        public bool warnedRootMotionClipConflict;
    }

    public enum ObstacleType
    {
        Puddle,
        Bush
    }

    public enum HorseSide
    {
        Random,
        Left,
        Right
    }

    private void Awake()
    {
        // 运行时强制启用本地锚定，避免旧场景中的序列化值仍为 false 导致校准不生效。
        keepHorseLocalAnchored = true;
        calibrateHorseLocalRotation = true;

        if (autoResolveHorseReferences)
        {
            ResolveHorseReferences();
        }

        _left = new HorseState { animator = leftHorseAnimator };
        _right = new HorseState { animator = rightHorseAnimator };

        if (disableHorseRootMotion)
        {
            if (_left.animator != null) _left.animator.applyRootMotion = false;
            if (_right.animator != null) _right.animator.applyRootMotion = false;
        }

        if (keepHorseLocalAnchored)
        {
            CaptureHorseAnchors();
        }

        ScheduleNextDisobedientCheck(_left);
        ScheduleNextDisobedientCheck(_right);
        SyncAnimator(_left);
        SyncAnimator(_right);

        if (leftHorseAnimator == null || rightHorseAnimator == null)
        {
            Debug.LogWarning("DesktopCarriagePrototype: 未能自动找到两匹马的 Animator。请确认马在场景中且带有 Animator 组件。", this);
        }
    }

    public Transform LeftHorseRoot => leftHorseRoot != null ? leftHorseRoot : leftHorseAnimator != null ? leftHorseAnimator.transform : null;
    public Transform RightHorseRoot => rightHorseRoot != null ? rightHorseRoot : rightHorseAnimator != null ? rightHorseAnimator.transform : null;

    private void Update()
    {
        bool forward = Input.GetKey(forwardKey);
        bool backward = Input.GetKey(backwardKey);
        bool left = Input.GetKey(leftKey);
        bool right = Input.GetKey(rightKey);

        _manualSteerInput = (right ? 1f : 0f) - (left ? 1f : 0f);
        _isLateralOnlyInput = !forward && !backward && (left ^ right);

        // 双马固定联动: WASD 控制整组前后左右。
        float sharedTargetSpeed = GetDesiredMoveSpeedTarget(forward, backward, left, right);
        UpdateHorseInput(_left, sharedTargetSpeed, recoverLeftKey);
        UpdateHorseInput(_right, sharedTargetSpeed, recoverRightKey);

        TryTriggerDisobedient(_left);
        TryTriggerDisobedient(_right);

        ApplyTeamDisobedienceLock();

        MoveCarriage();
        DebugTick();
    }

    public void TriggerObstacleReaction(ObstacleType obstacleType, Transform hitTransform)
    {
        if (!enableObstacleTrigger)
        {
            if (enableObstacleDebugLogs)
            {
                Debug.Log($"DesktopCarriagePrototype: 障碍触发被关闭，忽略 type={obstacleType}", this);
            }
            return;
        }

        HorseState targetHorse = ResolveTargetHorseFromTransform(hitTransform);
        string sourceName = hitTransform != null ? hitTransform.name : "<null>";
        if (targetHorse == null)
        {
            if (enableObstacleDebugLogs)
            {
                Debug.LogWarning($"DesktopCarriagePrototype: 未从碰撞体识别到左右马，source={sourceName}，将回退随机马。", this);
            }
            targetHorse = ResolveTargetHorse(HorseSide.Random);
        }
        if (targetHorse == null)
        {
            if (enableObstacleDebugLogs)
            {
                Debug.LogError($"DesktopCarriagePrototype: 无法确定目标马，source={sourceName}", this);
            }
            return;
        }

        string horseName = targetHorse == _left ? "Left" : targetHorse == _right ? "Right" : "Unknown";

        // 障碍触发仅播放扬蹄动画，不进入不听话锁车逻辑。
        if (!targetHorse.isDisobedient)
        {
            string triggerName = obstacleType == ObstacleType.Puddle ? obstacleWaterTriggerName : obstacleBushTriggerName;
            bool sent = SetTriggerIfExists(targetHorse.animator, triggerName);
            if (sent)
            {
                targetHorse.obstacleSlowUntilTime = Time.time + Mathf.Max(0.1f, obstacleRearSlowDuration);
            }
            if (enableObstacleDebugLogs)
            {
                Debug.Log(
                    $"DesktopCarriagePrototype: 障碍触发 type={obstacleType}, source={sourceName}, horse={horseName}, trigger={triggerName}, sent={sent}",
                    this
                );
            }
        }
        else if (enableObstacleDebugLogs)
        {
            Debug.Log($"DesktopCarriagePrototype: 目标马当前处于不听话状态，跳过障碍扬蹄。horse={horseName}", this);
        }
    }

    public void TriggerObstacleReaction(ObstacleType obstacleType)
    {
        TriggerObstacleReaction(obstacleType, null);
    }

    private HorseState ResolveTargetHorseFromTransform(Transform hitTransform)
    {
        if (hitTransform == null)
        {
            return null;
        }

        Transform leftRoot = LeftHorseRoot;
        if (leftRoot != null && hitTransform.IsChildOf(leftRoot))
        {
            return _left;
        }

        Transform rightRoot = RightHorseRoot;
        if (rightRoot != null && hitTransform.IsChildOf(rightRoot))
        {
            return _right;
        }

        return null;
    }

    private HorseState ResolveTargetHorse(HorseSide side)
    {
        if (side == HorseSide.Left)
        {
            return _left;
        }

        if (side == HorseSide.Right)
        {
            return _right;
        }

        if (_left != null && _right != null)
        {
            bool leftFree = !_left.isDisobedient;
            bool rightFree = !_right.isDisobedient;

            if (leftFree && !rightFree) return _left;
            if (rightFree && !leftFree) return _right;

            return UnityEngine.Random.value < 0.5f ? _left : _right;
        }

        return _left ?? _right;
    }

    private void LateUpdate()
    {
        CalibrateHorseLocalPose();
        CalibrateHorseRootRotation();
    }

    private void ApplyTeamDisobedienceLock()
    {
        // 规则: 任意一匹不听话时，整组马都必须停下，直到全部恢复。
        if (!_left.isDisobedient && !_right.isDisobedient)
        {
            return;
        }

        _left.isRunning = false;
        _right.isRunning = false;
        _left.moveSpeed = 0f;
        _right.moveSpeed = 0f;

        SyncAnimator(_left);
        SyncAnimator(_right);
    }

    private void UpdateHorseInput(HorseState horse, float targetMoveSpeed, KeyCode whipKey)
    {
        horse.moveSpeed = StepMoveSpeed(horse.moveSpeed, targetMoveSpeed);
        bool reinMoving = Mathf.Abs(horse.moveSpeed) > 0.01f;

        if (horse.isDisobedient)
        {
            horse.isRunning = false;
            horse.moveSpeed = 0f;

            if (Input.GetKeyDown(whipKey))
            {
                horse.isDisobedient = false;
                horse.disobedientType = DisobedientType.None;
                horse.moveSpeed = StepMoveSpeed(0f, targetMoveSpeed);
                horse.isRunning = Mathf.Abs(horse.moveSpeed) > 0.01f;
                SetTriggerIfExists(horse.animator, RecoverHash, "Recover");
                ScheduleNextDisobedientCheck(horse);
            }
        }
        else
        {
            horse.isRunning = reinMoving;
        }

        SyncAnimator(horse);
    }

    private static float GetDesiredMoveSpeedTarget(bool forward, bool backward, bool left, bool right)
    {
        // 需求: W前进(可跑), S后退, A/D左右移动仅走路速度。
        if (backward)
        {
            return -0.5f;
        }

        if (forward)
        {
            return 1f;
        }

        if (left ^ right)
        {
            return 0.5f;
        }

        return 0f;
    }

    private float StepMoveSpeed(float current, float target)
    {
        if (Mathf.Abs(target) < 0.0001f)
        {
            return Mathf.MoveTowards(current, 0f, releaseRampDownRate * Time.deltaTime);
        }

        float rate = target > 0f ? forwardRampUpRate : backwardRampUpRate;
        return Mathf.MoveTowards(current, target, rate * Time.deltaTime);
    }

    private void TryTriggerDisobedient(HorseState horse)
    {
        if (horse.isDisobedient || Time.time < horse.nextDisobedientCheckTime)
        {
            return;
        }

        bool trigger = UnityEngine.Random.value <= disobedientChancePerCheck;
        if (trigger)
        {
            horse.isDisobedient = true;
            horse.isRunning = false;
            horse.moveSpeed = 0f;

            float pick = UnityEngine.Random.value;
            if (pick < 0.5f)
            {
                horse.disobedientType = DisobedientType.TurnLeft;
            }
            else
            {
                horse.disobedientType = DisobedientType.TurnRight;
            }
        }

        ScheduleNextDisobedientCheck(horse);
        SyncAnimator(horse);
    }

    private void MoveCarriage()
    {
        float command = (_left.moveSpeed + _right.moveSpeed) * 0.5f;
        float targetSpeed;
        if (command >= 0f)
        {
            // 纯左右输入时只允许走路速度。
            bool lateralOnly = _isLateralOnlyInput;
            float forwardCap = lateralOnly ? maxLateralWalkSpeed : maxForwardSpeed;
            targetSpeed = forwardCap * command;
        }
        else
        {
            targetSpeed = maxBackwardSpeed * command;
        }

        // 单侧发力时降低线速度，更多体现偏转。
        bool singleSideMove = Mathf.Abs(_left.moveSpeed) > 0.01f ^ Mathf.Abs(_right.moveSpeed) > 0.01f;
        if (singleSideMove)
        {
            targetSpeed *= singleHorseSpeedFactor;
        }

        if (_left.isDisobedient || _right.isDisobedient)
        {
            targetSpeed *= disobedientDragFactor;
        }

        bool leftRearSlow = Time.time < _left.obstacleSlowUntilTime;
        bool rightRearSlow = Time.time < _right.obstacleSlowUntilTime;
        if (leftRearSlow || rightRearSlow)
        {
            targetSpeed *= Mathf.Clamp(obstacleRearSpeedFactor, 0.1f, 1f);
        }

        float blend = targetSpeed > _currentSpeed ? accel : decel;
        _currentSpeed = Mathf.MoveTowards(_currentSpeed, targetSpeed, blend * Time.deltaTime);

        Vector3 moveForward = transform.forward;
        if (leftHorseRoot != null && rightHorseRoot != null)
        {
            Vector3 pairForward = leftHorseRoot.forward + rightHorseRoot.forward;
            if (pairForward.sqrMagnitude > 0.0001f)
            {
                moveForward = pairForward.normalized;
            }
        }

        transform.position += moveForward * (_currentSpeed * Time.deltaTime);

        float steer = _manualSteerInput;
        if (_left.isRunning && !_right.isRunning) steer = 1f;
        if (_right.isRunning && !_left.isRunning) steer = -1f;

        if (_left.isDisobedient && !_right.isDisobedient) steer += 0.5f;
        if (_right.isDisobedient && !_left.isDisobedient) steer -= 0.5f;

        transform.Rotate(0f, steer * turnSpeed * Time.deltaTime, 0f);
    }

    private void SyncAnimator(HorseState horse)
    {
        if (horse.animator == null)
        {
            if (enableDebugLogs && !horse.warnedNoAnimator)
            {
                Debug.LogWarning("DesktopCarriagePrototype: 当前马匹未绑定 Animator，参数无法写入。", this);
                horse.warnedNoAnimator = true;
            }
            return;
        }

        bool hasMoveSpeed = HasParam(horse.animator, "MoveSpeed", AnimatorControllerParameterType.Float);
        bool hasIsDisobedient = HasParam(horse.animator, "IsDisobedient", AnimatorControllerParameterType.Bool);
        bool hasDisobedientType = HasParam(horse.animator, "DisobedientType", AnimatorControllerParameterType.Int);

        if (enableDebugLogs)
        {
            if (!hasMoveSpeed && !horse.warnedMissingMoveSpeed)
            {
                Debug.LogWarning(
                    $"DesktopCarriagePrototype: Animator '{horse.animator.name}' 缺少 Float 参数 MoveSpeed。Controller={GetControllerName(horse.animator)} Params=[{GetParamSummary(horse.animator)}]",
                    horse.animator
                );
                horse.warnedMissingMoveSpeed = true;
            }

            if (!hasIsDisobedient && !horse.warnedMissingDisobedient)
            {
                Debug.LogWarning(
                    $"DesktopCarriagePrototype: Animator '{horse.animator.name}' 缺少 Bool 参数 IsDisobedient。Controller={GetControllerName(horse.animator)} Params=[{GetParamSummary(horse.animator)}]",
                    horse.animator
                );
                horse.warnedMissingDisobedient = true;
            }

            if (!hasDisobedientType && !horse.warnedMissingDisobedientType)
            {
                Debug.LogWarning(
                    $"DesktopCarriagePrototype: Animator '{horse.animator.name}' 缺少 Int 参数 DisobedientType。Controller={GetControllerName(horse.animator)} Params=[{GetParamSummary(horse.animator)}]",
                    horse.animator
                );
                horse.warnedMissingDisobedientType = true;
            }
        }

        SetBoolIfExists(horse.animator, IsRunningHash, "IsRunning", horse.isRunning);
        SetBoolIfExists(horse.animator, IsDisobedientHash, "IsDisobedient", horse.isDisobedient);
        SetIntIfExists(horse.animator, DisobedientTypeHash, "DisobedientType", (int)horse.disobedientType);
        SetFloatIfExists(horse.animator, MoveSpeedHash, "MoveSpeed", horse.moveSpeed);
    }

    private void ScheduleNextDisobedientCheck(HorseState horse)
    {
        float delay = UnityEngine.Random.Range(minDisobedientInterval, maxDisobedientInterval);
        horse.nextDisobedientCheckTime = Time.time + delay;
    }

    private static bool HasParam(Animator animator, string paramName, AnimatorControllerParameterType type)
    {
        string target = paramName.Trim();
        foreach (var p in animator.parameters)
        {
            if (p.name.Trim() == target && p.type == type)
            {
                return true;
            }
        }

        return false;
    }

    private static void SetBoolIfExists(Animator animator, int hash, string name, bool value)
    {
        if (HasParam(animator, name, AnimatorControllerParameterType.Bool))
        {
            animator.SetBool(hash, value);
        }
    }

    private static void SetIntIfExists(Animator animator, int hash, string name, int value)
    {
        if (HasParam(animator, name, AnimatorControllerParameterType.Int))
        {
            animator.SetInteger(hash, value);
        }
    }

    private static void SetTriggerIfExists(Animator animator, int hash, string name)
    {
        if (HasParam(animator, name, AnimatorControllerParameterType.Trigger))
        {
            animator.SetTrigger(hash);
        }
    }

    private static bool SetTriggerIfExists(Animator animator, string name)
    {
        if (animator == null || string.IsNullOrWhiteSpace(name))
        {
            return false;
        }

        if (HasParam(animator, name, AnimatorControllerParameterType.Trigger))
        {
            animator.SetTrigger(name.Trim());
            return true;
        }

        return false;
    }

    private static void SetFloatIfExists(Animator animator, int hash, string name, float value)
    {
        if (HasParam(animator, name, AnimatorControllerParameterType.Float))
        {
            animator.SetFloat(hash, value);
        }
    }

    private void ResolveHorseReferences()
    {
        if (leftHorseAnimator == null || rightHorseAnimator == null)
        {
            Animator[] candidates = GetComponentsInChildren<Animator>(true);
            if (candidates.Length < 2)
            {
                candidates = FindObjectsOfType<Animator>(true);
            }

            if (candidates.Length >= 2)
            {
                // 尽量筛选马对象，避免拿到别的角色 Animator。
                Animator[] horseCandidates = Array.FindAll(candidates, a =>
                {
                    string n = a.name.ToLowerInvariant();
                    string root = a.transform.root.name.ToLowerInvariant();
                    return n.Contains("horse") || root.Contains("horse") || root.Contains("lphorse");
                });

                if (horseCandidates.Length >= 2)
                {
                    candidates = horseCandidates;
                }

                Array.Sort(candidates, (a, b) =>
                {
                    float aDist = (a.transform.position - transform.position).sqrMagnitude;
                    float bDist = (b.transform.position - transform.position).sqrMagnitude;
                    int distCmp = aDist.CompareTo(bDist);
                    if (distCmp != 0)
                    {
                        return distCmp;
                    }

                    Vector3 aLocal = transform.InverseTransformPoint(a.transform.position);
                    Vector3 bLocal = transform.InverseTransformPoint(b.transform.position);
                    return aLocal.x.CompareTo(bLocal.x);
                });

                leftHorseAnimator = candidates[0];
                rightHorseAnimator = candidates[1];
            }
        }

        if (leftHorseRoot == null && leftHorseAnimator != null)
        {
            leftHorseRoot = ResolveHorseRootTransform(leftHorseAnimator);
        }

        if (rightHorseRoot == null && rightHorseAnimator != null)
        {
            rightHorseRoot = ResolveHorseRootTransform(rightHorseAnimator);
        }

        // 若左右解析到了同一个root，会互相覆盖校准目标，直接回退到各自Animator节点。
        if (leftHorseRoot != null && rightHorseRoot != null && leftHorseRoot == rightHorseRoot)
        {
            if (leftHorseAnimator != null)
            {
                leftHorseRoot = leftHorseAnimator.transform;
            }

            if (rightHorseAnimator != null)
            {
                rightHorseRoot = rightHorseAnimator.transform;
            }
        }

        if (leftHorseAnimator != null && rightHorseAnimator != null)
        {
            Debug.Log(
                $"DesktopCarriagePrototype: 已绑定左马 Animator={leftHorseAnimator.name}#{leftHorseAnimator.GetInstanceID()} path={GetTransformPath(leftHorseAnimator.transform)} | " +
                $"右马 Animator={rightHorseAnimator.name}#{rightHorseAnimator.GetInstanceID()} path={GetTransformPath(rightHorseAnimator.transform)}",
                this
            );
        }
    }

    private void CaptureHorseAnchors()
    {
        if (leftHorseRoot == null || rightHorseRoot == null)
        {
            return;
        }

        _leftAnchorLocalPos = leftHorseRoot.localPosition;
        _rightAnchorLocalPos = rightHorseRoot.localPosition;
        _leftAnchorLocalRot = leftHorseRoot.localRotation;
        _rightAnchorLocalRot = rightHorseRoot.localRotation;
        _hasAnchors = true;
    }

    private Transform ResolveHorseRootTransform(Animator animator)
    {
        if (animator == null)
        {
            return null;
        }

        Transform t = animator.transform;
        while (t != null && t.parent != null && t.parent != transform)
        {
            t = t.parent;
        }

        // 优先返回挂在本脚本对象下的直接子节点；若不存在则回退到Animator节点。
        return t != null && t.parent == transform ? t : animator.transform;
    }

    private void CalibrateHorseLocalPose()
    {
        if (!keepHorseLocalAnchored)
        {
            return;
        }

        if (leftHorseRoot == null || rightHorseRoot == null || leftHorseRoot == rightHorseRoot)
        {
            return;
        }

        if (!_hasAnchors)
        {
            CaptureHorseAnchors();
        }

        if (!_hasAnchors)
        {
            return;
        }

        // 双马约束: 仅X互为相反数，其他分量强制跟随右马。
        float mirrorAbsX = Mathf.Abs(_rightAnchorLocalPos.x);
        float sharedY = _rightAnchorLocalPos.y;
        float sharedZ = _rightAnchorLocalPos.z;

        bool leftIsNegativeX = _leftAnchorLocalPos.x <= _rightAnchorLocalPos.x;
        float leftX = leftIsNegativeX ? -mirrorAbsX : mirrorAbsX;
        float rightX = -leftX;

        Vector3 leftTargetPos = new Vector3(leftX, sharedY, sharedZ);
        Vector3 rightTargetPos = new Vector3(rightX, sharedY, sharedZ);
        Quaternion sharedRot = _rightAnchorLocalRot;

        CalibrateOneHorse(leftHorseRoot, leftTargetPos, sharedRot, calibrateHorseLocalRotation);
        CalibrateOneHorse(rightHorseRoot, rightTargetPos, sharedRot, calibrateHorseLocalRotation);
    }

    private void CalibrateOneHorse(Transform horseRoot, Vector3 targetLocalPos, Quaternion targetLocalRot, bool calibrateRotation)
    {
        if (horseRoot == null)
        {
            return;
        }

        horseRoot.localPosition = targetLocalPos;

        if (!calibrateRotation)
        {
            return;
        }

        horseRoot.localRotation = targetLocalRot;
    }

    private void CalibrateHorseRootRotation()
    {
        if (!keepHorseRootRotationZero)
        {
            return;
        }

        // 与本地锚定旋转校准共存时会互相拉扯，导致抽搐。
        if (keepHorseLocalAnchored)
        {
            return;
        }

        // 避免运动过程中强制归零导致动画循环点出现闪回。
        if (calibrateRootOnlyWhenStopped)
        {
            bool moving = Mathf.Abs(_left.moveSpeed) > 0.01f || Mathf.Abs(_right.moveSpeed) > 0.01f;
            if (moving)
            {
                return;
            }
        }

        if (leftHorseRoot != null)
        {
            float angle = Quaternion.Angle(leftHorseRoot.localRotation, Quaternion.identity);
            if (angle > rootCalibrateDeadZoneDeg)
            {
                leftHorseRoot.localRotation = Quaternion.Slerp(
                    leftHorseRoot.localRotation,
                    Quaternion.identity,
                    rootCalibrateLerpSpeed * Time.deltaTime
                );
            }
        }

        if (rightHorseRoot != null)
        {
            float angle = Quaternion.Angle(rightHorseRoot.localRotation, Quaternion.identity);
            if (angle > rootCalibrateDeadZoneDeg)
            {
                rightHorseRoot.localRotation = Quaternion.Slerp(
                    rightHorseRoot.localRotation,
                    Quaternion.identity,
                    rootCalibrateLerpSpeed * Time.deltaTime
                );
            }
        }
    }

    private void DebugTick()
    {
        if (!enableDebugLogs)
        {
            return;
        }

        if (Time.time < _nextDebugLogTime)
        {
            return;
        }

        _nextDebugLogTime = Time.time + Mathf.Max(0.1f, debugLogInterval);

        string leftState = GetStateName(_left.animator);
        string rightState = GetStateName(_right.animator);

        WarnRootMotionClipConflict(_left, leftState);
        WarnRootMotionClipConflict(_right, rightState);

        Debug.Log(
            $"[HorseDebug] L(speed={_left.moveSpeed:F2}, disob={_left.isDisobedient}, type={(int)_left.disobedientType}, state={leftState}) | " +
            $"R(speed={_right.moveSpeed:F2}, disob={_right.isDisobedient}, type={(int)_right.disobedientType}, state={rightState}) | " +
            $"carSpeed={_currentSpeed:F2}",
            this
        );
    }

    private void WarnRootMotionClipConflict(HorseState horse, string clipName)
    {
        if (!enableDebugLogs || horse == null || horse.animator == null || string.IsNullOrEmpty(clipName))
        {
            return;
        }

        if (horse.warnedRootMotionClipConflict)
        {
            return;
        }

        bool rmLike = clipName.Contains("_RM") || clipName.Contains("RootMotion");
        if (rmLike && !horse.animator.applyRootMotion)
        {
            Debug.LogWarning(
                $"DesktopCarriagePrototype: 当前播放 {clipName} 且 Animator.applyRootMotion=false，可能在循环点出现位姿回跳。建议将该Clip的 Root Transform Position(XZ) 设为 Bake Into Pose，或改用非RM动画。",
                horse.animator
            );
            horse.warnedRootMotionClipConflict = true;
        }
    }

    private static string GetStateName(Animator animator)
    {
        if (animator == null)
        {
            return "<no animator>";
        }

        AnimatorClipInfo[] clips = animator.GetCurrentAnimatorClipInfo(0);
        if (clips != null && clips.Length > 0 && clips[0].clip != null)
        {
            return clips[0].clip.name;
        }

        AnimatorStateInfo info = animator.GetCurrentAnimatorStateInfo(0);
        return $"stateHash:{info.shortNameHash}";
    }

    private static string GetControllerName(Animator animator)
    {
        if (animator == null || animator.runtimeAnimatorController == null)
        {
            return "<null>";
        }

        return animator.runtimeAnimatorController.name;
    }

    private static string GetParamSummary(Animator animator)
    {
        if (animator == null || animator.parameters == null || animator.parameters.Length == 0)
        {
            return "<none>";
        }

        string[] names = new string[animator.parameters.Length];
        for (int i = 0; i < animator.parameters.Length; i++)
        {
            AnimatorControllerParameter p = animator.parameters[i];
            names[i] = $"'{p.name}':{p.type}";
        }

        return string.Join(", ", names);
    }

    private static string GetTransformPath(Transform t)
    {
        if (t == null)
        {
            return "<null>";
        }

        string path = t.name;
        while (t.parent != null)
        {
            t = t.parent;
            path = t.name + "/" + path;
        }

        return path;
    }

}
