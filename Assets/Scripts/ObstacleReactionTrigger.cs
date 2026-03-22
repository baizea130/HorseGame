using UnityEngine;

[RequireComponent(typeof(Collider))]
public class ObstacleReactionTrigger : MonoBehaviour
{
    public DesktopCarriagePrototype controller;
    public DesktopCarriagePrototype.ObstacleType obstacleType = DesktopCarriagePrototype.ObstacleType.Puddle;
    public string requiredRootNameContains = "";
    public float retriggerCooldown = 3f;
    public bool enableDebugLogs = true;

    private float _nextTriggerTime;

    private void Reset()
    {
        Collider c = GetComponent<Collider>();
        c.isTrigger = true;
    }

    private void Awake()
    {
        if (controller == null)
        {
            controller = FindObjectOfType<DesktopCarriagePrototype>();
            if (enableDebugLogs && controller != null)
            {
                Debug.Log($"ObstacleReactionTrigger[{name}]: 自动找到 controller={controller.name}", this);
            }
        }
        else if (enableDebugLogs)
        {
            Debug.Log($"ObstacleReactionTrigger[{name}]: 使用手动指定 controller={controller.name}", this);
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        TryTrigger(other);
    }

    private void OnTriggerStay(Collider other)
    {
        TryTrigger(other);
    }

    private void TryTrigger(Collider other)
    {
        if (Time.time < _nextTriggerTime)
        {
            if (enableDebugLogs)
            {
                Debug.Log($"ObstacleReactionTrigger[{name}]: 冷却中，忽略 {other.name} (剩余 {(Mathf.Max(0f, _nextTriggerTime - Time.time)):F2}s)", this);
            }
            return;
        }

        if (controller == null)
        {
            if (enableDebugLogs)
            {
                Debug.LogWarning($"ObstacleReactionTrigger[{name}]: controller 为空，无法触发。", this);
            }
            return;
        }

        if (!string.IsNullOrEmpty(requiredRootNameContains))
        {
            string rootName = other.transform.root.name;
            if (!rootName.Contains(requiredRootNameContains))
            {
                if (enableDebugLogs)
                {
                    Debug.Log($"ObstacleReactionTrigger[{name}]: 根节点过滤未通过。root={rootName}, 规则包含={requiredRootNameContains}", this);
                }
                return;
            }
        }

        if (enableDebugLogs)
        {
            Debug.Log($"ObstacleReactionTrigger[{name}]: 命中 {other.name}, type={obstacleType}, root={other.transform.root.name}", this);
        }

        controller.TriggerObstacleReaction(obstacleType, other.transform);
        _nextTriggerTime = Time.time + Mathf.Max(0.1f, retriggerCooldown);
    }
}
