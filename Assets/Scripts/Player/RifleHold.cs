using UnityEngine;

// Keeps the rifle in front of the chest, pointed at the target, and puts both hands on it.
// Must sit on the Animator's GameObject, with "IK Pass" enabled on the controller layer.
[RequireComponent(typeof(Animator))]
public class RifleHold : MonoBehaviour
{
    [SerializeField] Transform rifle;

    // Offsets are in the rifle's aim space (x right, y up, z forward), in metres.
    [SerializeField] Vector3 rifleOffset = new Vector3(0.12f, -0.05f, 0.3f);
    [SerializeField] Vector3 rightWrist = new Vector3(0.04f, -0.07f, -0.2f);
    [SerializeField] Vector3 leftWrist = new Vector3(-0.07f, -0.07f, 0.06f);

    Animator animator;
    AllyBot bot;

    void OnAnimatorIK(int layerIndex)
    {
        if (!rifle) return;
        if (!animator) animator = GetComponent<Animator>();
        if (!bot) bot = GetComponentInParent<AllyBot>();

        Transform root = transform.parent ? transform.parent : transform;
        Vector3 chest = animator.bodyPosition + Vector3.up * 0.3f;

        Vector3 direction = root.forward;
        if (bot && bot.AimPoint.HasValue)
        {
            Vector3 toTarget = bot.AimPoint.Value - chest;
            // Ignore targets behind or right on top of us, the arms cannot follow them.
            if (toTarget.sqrMagnitude > 1f && Vector3.Angle(root.forward, toTarget) < 60f)
                direction = toTarget.normalized;
        }

        Quaternion aim = Quaternion.LookRotation(direction);
        Vector3 position = chest + aim * rifleOffset;
        rifle.SetPositionAndRotation(position, aim);

        Hold(AvatarIKGoal.RightHand, AvatarIKHint.RightElbow,
            position + aim * rightWrist, aim * Quaternion.Euler(0f, 0f, -90f),
            chest + aim * new Vector3(0.5f, -0.5f, 0f));
        Hold(AvatarIKGoal.LeftHand, AvatarIKHint.LeftElbow,
            position + aim * leftWrist, aim * Quaternion.Euler(0f, 45f, 90f),
            chest + aim * new Vector3(-0.4f, -0.6f, 0.1f));
    }

    void Hold(AvatarIKGoal hand, AvatarIKHint elbow, Vector3 position, Quaternion rotation, Vector3 elbowPosition)
    {
        animator.SetIKPositionWeight(hand, 1f);
        animator.SetIKRotationWeight(hand, 1f);
        animator.SetIKPosition(hand, position);
        animator.SetIKRotation(hand, rotation);
        animator.SetIKHintPositionWeight(elbow, 1f);
        animator.SetIKHintPosition(elbow, elbowPosition);
    }
}
