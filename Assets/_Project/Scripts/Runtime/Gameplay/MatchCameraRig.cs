using UnityEngine;

namespace DefendOrAttack.Gameplay
{
    /// <summary>
    /// Temporary camera: frames the local player's avatar from behind, facing the enemy side.
    /// Replaced by the Cinemachine over-the-shoulder rig in the player-character step.
    /// </summary>
    public class MatchCameraRig : MonoBehaviour
    {
        [SerializeField] Vector3 offset = new(0f, 7f, -11f);
        [SerializeField] float lookHeight = 1.5f;
        [SerializeField, Min(0)] float followSharpness = 6f;

        Transform target;

        void OnEnable() => PlayerCharacter.LocalPlayerSpawned += OnLocalPlayerSpawned;
        void OnDisable() => PlayerCharacter.LocalPlayerSpawned -= OnLocalPlayerSpawned;

        void OnLocalPlayerSpawned(PlayerCharacter character)
        {
            target = character.transform;
            Snap();
        }

        void Snap()
        {
            transform.position = DesiredPosition();
            transform.rotation = DesiredRotation();
        }

        Vector3 DesiredPosition() => target.position + target.rotation * offset;
        Quaternion DesiredRotation() => Quaternion.LookRotation(target.position + Vector3.up * lookHeight - DesiredPosition());

        void LateUpdate()
        {
            if (target == null) return;
            float t = 1f - Mathf.Exp(-followSharpness * Time.deltaTime);
            transform.position = Vector3.Lerp(transform.position, DesiredPosition(), t);
            transform.rotation = Quaternion.Slerp(transform.rotation, DesiredRotation(), t);
        }
    }
}
