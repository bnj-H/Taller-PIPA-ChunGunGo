using UnityEngine;

/// <summary>
/// Menu-only two-handed grip for the chungungo.
/// Keeps the existing idle animation and gun, but aims the gun along the
/// character's forward direction and solves the support arm so both paws
/// stay on the weapon instead of letting it cross the body.
/// Runs after the Animator so the body and legs keep their animated pose.
/// </summary>
[DefaultExecutionOrder(10000)]
[DisallowMultipleComponent]
public sealed class MenuWeaponGrip : MonoBehaviour
{
    [Header("Support hand")]
    [Tooltip("Distance along the barrel, from the trigger hand, where the support paw holds the weapon.")]
    [SerializeField, Min(0.05f)] private float supportDistance = 0.30f;

    [Tooltip("How far below the barrel axis the support paw sits.")]
    [SerializeField] private float supportDrop = 0.025f;

    [Tooltip("How much the support index curls around the weapon, per joint.")]
    [SerializeField] private float supportFingerCurl = 20f;

    private Animator animator;
    private Transform weapon;
    private Transform rightHand;
    private Transform leftUpperArm;
    private Transform leftLowerArm;
    private Transform leftHand;
    private readonly Transform[] supportFinger = new Transform[4];

    private void Awake()
    {
        animator = GetComponentInChildren<Animator>();
        if (animator == null || !animator.isHuman)
        {
            enabled = false;
            return;
        }

        rightHand = animator.GetBoneTransform(HumanBodyBones.RightHand);
        leftUpperArm = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
        leftLowerArm = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
        leftHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
        weapon = FindWeapon();

        if (rightHand == null || leftUpperArm == null || leftLowerArm == null || leftHand == null || weapon == null)
        {
            enabled = false;
            return;
        }

        for (int i = 0; i < supportFinger.Length; i++)
            supportFinger[i] = leftHand.Find("mixamorig:LeftHandIndex" + (i + 1));
    }

    private Transform FindWeapon()
    {
        foreach (Transform child in GetComponentsInChildren<Transform>(true))
        {
            if (child.name == "PlayerWeapon")
                return child;
        }

        return null;
    }

    private void LateUpdate()
    {
        Vector3 forward = transform.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.0001f)
            return;
        forward.Normalize();

        // Character_Gun's barrel runs along its local -Y axis, so this makes
        // the muzzle point where the character is facing.
        Quaternion gunRotation = Quaternion.LookRotation(forward, Vector3.up) * Quaternion.Euler(-90f, 0f, 0f);
        weapon.rotation = gunRotation;

        Vector3 barrel = gunRotation * Vector3.down;
        Vector3 supportTarget = weapon.position + barrel * supportDistance + Vector3.down * supportDrop;
        SolveTwoBone(leftUpperArm, leftLowerArm, leftHand, supportTarget);

        // Palm up under the handguard, fingers wrapping across the gun.
        leftHand.rotation = Quaternion.LookRotation(Vector3.up, transform.right);

        if (supportFingerCurl > 0.001f)
        {
            Quaternion curl = Quaternion.Euler(supportFingerCurl, 0f, 0f);
            for (int i = 0; i < supportFinger.Length; i++)
            {
                if (supportFinger[i] != null)
                    supportFinger[i].localRotation *= curl;
            }
        }
    }

    private static void SolveTwoBone(Transform upper, Transform lower, Transform end, Vector3 target)
    {
        Vector3 shoulder = upper.position;
        Vector3 elbow = lower.position;
        Vector3 hand = end.position;

        float upperLength = (elbow - shoulder).magnitude;
        float lowerLength = (hand - elbow).magnitude;
        if (upperLength < 0.0001f || lowerLength < 0.0001f)
            return;

        Vector3 toTarget = target - shoulder;
        if (toTarget.sqrMagnitude < 0.000001f)
            return;

        float reach = Mathf.Min(toTarget.magnitude, upperLength + lowerLength - 0.0005f);
        Vector3 direction = toTarget.normalized;

        // Keep the animated bend plane so the elbow keeps pointing naturally.
        Vector3 bendOffset = (elbow - shoulder) - Vector3.Dot(elbow - shoulder, direction) * direction;
        Vector3 bend = bendOffset.sqrMagnitude > 0.000001f ? bendOffset.normalized : Vector3.down;

        float along = (upperLength * upperLength - lowerLength * lowerLength + reach * reach) / (2f * reach);
        float height = Mathf.Sqrt(Mathf.Max(0f, upperLength * upperLength - along * along));
        Vector3 newElbow = shoulder + direction * along + bend * height;

        upper.rotation = Quaternion.FromToRotation(elbow - shoulder, newElbow - shoulder) * upper.rotation;

        elbow = lower.position;
        hand = end.position;
        lower.rotation = Quaternion.FromToRotation(hand - elbow, target - elbow) * lower.rotation;
    }
}
