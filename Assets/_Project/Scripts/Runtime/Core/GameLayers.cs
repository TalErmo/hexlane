using UnityEngine;

namespace DefendOrAttack.Core
{
    /// <summary>
    /// Single source of truth for physics layers and the collision matrix (GDD Part 3, section 1.3).
    /// The editor tool "Defend or Attack > Setup > Configure Project" writes these into the project settings,
    /// and <see cref="ApplyCollisionMatrix"/> re-applies them at runtime as a safety net.
    /// </summary>
    public static class GameLayers
    {
        public const int Default = 0;
        public const int Environment = 6;
        public const int PlayerTeamA = 8;
        public const int PlayerTeamB = 9;
        public const int UnitTeamA = 10;
        public const int UnitTeamB = 11;
        public const int BuildingTeamA = 12;
        public const int BuildingTeamB = 13;
        public const int ProjectileTeamA = 14;
        public const int ProjectileTeamB = 15;
        public const int UnitNeutral = 16;
        public const int Zone = 17;         // Trigger volumes: bushes, smoke, traps, heal zones.
        public const int MinimapIcon = 18;  // Rendered only by the minimap / tactical cameras.
        public const int BuildSocket = 19;  // Raycast targets for the tactical build map.
        public const int Pickup = 20;       // Gold coins.

        /// <summary>Index → name, used by the editor setup tool.</summary>
        public static readonly (int index, string name)[] Definitions =
        {
            (Environment, "Environment"),
            (PlayerTeamA, "Player_TeamA"),
            (PlayerTeamB, "Player_TeamB"),
            (UnitTeamA, "Unit_TeamA"),
            (UnitTeamB, "Unit_TeamB"),
            (BuildingTeamA, "Building_TeamA"),
            (BuildingTeamB, "Building_TeamB"),
            (ProjectileTeamA, "Projectile_TeamA"),
            (ProjectileTeamB, "Projectile_TeamB"),
            (UnitNeutral, "Unit_Neutral"),
            (Zone, "Zone"),
            (MinimapIcon, "MinimapIcon"),
            (BuildSocket, "BuildSocket"),
            (Pickup, "Pickup"),
        };

        // ---------- Per-team lookups ----------

        public static int PlayerLayer(Team team) => team == Team.TeamB ? PlayerTeamB : PlayerTeamA;

        public static int UnitLayer(Team team) => team switch
        {
            Team.TeamA => UnitTeamA,
            Team.TeamB => UnitTeamB,
            _ => UnitNeutral,
        };

        public static int BuildingLayer(Team team) => team == Team.TeamB ? BuildingTeamB : BuildingTeamA;
        public static int ProjectileLayer(Team team) => team == Team.TeamB ? ProjectileTeamB : ProjectileTeamA;

        public static int Mask(params int[] layers)
        {
            int mask = 0;
            foreach (int layer in layers) mask |= 1 << layer;
            return mask;
        }

        public static int EnvironmentMask => Mask(Default, Environment);

        /// <summary>Everything a member of <paramref name="attacker"/> is allowed to damage.</summary>
        public static int HostileDamageableMask(Team attacker)
        {
            int mask = 1 << UnitNeutral;
            if (attacker != Team.TeamA) mask |= Mask(PlayerTeamA, UnitTeamA, BuildingTeamA);
            if (attacker != Team.TeamB) mask |= Mask(PlayerTeamB, UnitTeamB, BuildingTeamB);
            if (attacker == Team.Neutral) mask &= ~(1 << UnitNeutral);
            return mask;
        }

        /// <summary>Hostile damageables plus world geometry - used by projectile casts so walls stop shots.</summary>
        public static int ProjectileHitMask(Team attacker) => HostileDamageableMask(attacker) | EnvironmentMask;

        public static Team TeamOfLayer(int layer) => layer switch
        {
            PlayerTeamA or UnitTeamA or BuildingTeamA or ProjectileTeamA => Team.TeamA,
            PlayerTeamB or UnitTeamB or BuildingTeamB or ProjectileTeamB => Team.TeamB,
            UnitNeutral => Team.Neutral,
            _ => Team.None,
        };

        // ---------- Collision matrix ----------

        static bool IsPlayer(int l) => l == PlayerTeamA || l == PlayerTeamB;
        static bool IsUnit(int l) => l == UnitTeamA || l == UnitTeamB || l == UnitNeutral;
        static bool IsBuilding(int l) => l == BuildingTeamA || l == BuildingTeamB;
        static bool IsProjectile(int l) => l == ProjectileTeamA || l == ProjectileTeamB;
        static bool IsWorld(int l) => l == Default || l == Environment;

        static bool IsCustom(int l)
        {
            foreach (var d in Definitions) if (d.index == l) return true;
            return false;
        }

        /// <summary>
        /// Rules: no friendly fire; players pass through friendly units but are blocked by enemy units;
        /// friendly units ignore each other (NavMesh avoidance handles spacing); projectiles never hit projectiles;
        /// icon / socket layers never collide (queried with explicit raycast masks only).
        /// Returns null for pairs we do not manage (built-in layer vs built-in layer).
        /// </summary>
        public static bool? ShouldCollide(int a, int b)
        {
            if (!IsCustom(a) && !IsCustom(b)) return null;

            if (a == MinimapIcon || b == MinimapIcon) return false;
            if (a == BuildSocket || b == BuildSocket) return false;

            if (a == Pickup || b == Pickup)
            {
                int other = a == Pickup ? b : a;
                return IsWorld(other);
            }

            if (a == Zone || b == Zone)
            {
                int other = a == Zone ? b : a;
                return IsPlayer(other) || IsUnit(other);
            }

            if (IsProjectile(a) || IsProjectile(b))
            {
                if (IsProjectile(a) && IsProjectile(b)) return false;
                int projectile = IsProjectile(a) ? a : b;
                int other = projectile == a ? b : a;
                if (IsWorld(other)) return true;
                if (!IsCustom(other)) return false;
                return TeamOfLayer(projectile).IsHostileTo(TeamOfLayer(other));
            }

            Team teamA = TeamOfLayer(a);
            Team teamB = TeamOfLayer(b);

            // Player <-> friendly unit: pass through. Friendly units ignore each other.
            if ((IsPlayer(a) && IsUnit(b)) || (IsUnit(a) && IsPlayer(b)) || (IsUnit(a) && IsUnit(b)))
                return teamA != teamB;

            return true;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ApplyOnStartup() => ApplyCollisionMatrix();

        public static void ApplyCollisionMatrix()
        {
            for (int a = 0; a < 32; a++)
            for (int b = a; b < 32; b++)
            {
                bool? collide = ShouldCollide(a, b);
                if (collide.HasValue) Physics.IgnoreLayerCollision(a, b, !collide.Value);
            }
        }
    }
}
