using System.Collections.Generic;
using DefendOrAttack.Core;
using UnityEngine;

namespace DefendOrAttack.Gameplay
{
    public enum AnchorKind
    {
        MainBase,
        PlayerSpawn,
    }

    /// <summary>
    /// Scene marker (not networked) telling the server where to spawn team entities.
    /// The forward (blue) axis is the facing direction for spawned objects.
    /// </summary>
    public class TeamAnchor : MonoBehaviour
    {
        static readonly List<TeamAnchor> Active = new();

        public Team team = Team.TeamA;
        public AnchorKind kind = AnchorKind.PlayerSpawn;

        void OnEnable() => Active.Add(this);
        void OnDisable() => Active.Remove(this);

        public static TeamAnchor Find(Team team, AnchorKind kind)
        {
            foreach (TeamAnchor anchor in Active)
                if (anchor.team == team && anchor.kind == kind) return anchor;
            return null;
        }

        void OnDrawGizmos()
        {
            Gizmos.color = team == Team.TeamA ? Color.cyan : new Color(1f, 0.5f, 0.1f);
            float radius = kind == AnchorKind.MainBase ? 3f : 0.75f;
            Gizmos.DrawWireSphere(transform.position, radius);
            Gizmos.DrawRay(transform.position, transform.forward * radius * 2f);
        }
    }
}
