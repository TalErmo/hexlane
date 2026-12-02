using DefendOrAttack.Core;
using UnityEngine;

namespace DefendOrAttack.Data
{
    /// <summary>Data for one playable class (GDD Part 1, section 3). All values are tweakable in the Inspector.</summary>
    [CreateAssetMenu(fileName = "Character_", menuName = "Defend or Attack/Character Definition")]
    public class CharacterDefinition : ScriptableObject
    {
        [Header("Identity")]
        public CharacterRole role;
        public string displayName = "Character";
        [TextArea(2, 4)] public string description;

        [Header("Base Stats")]
        [Min(1)] public float maxHealth = 1000f;
        [Min(0)] public float moveSpeed = 5f;

        [Header("Placeholder Visuals")]
        public Color bodyColor = Color.gray;
        [Tooltip("Scale of the body capsule (x/z = girth, y = height). Colliders are NOT scaled by this.")]
        public Vector3 bodyScale = Vector3.one;
    }
}
