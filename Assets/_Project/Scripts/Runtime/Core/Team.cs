namespace DefendOrAttack.Core
{
    /// <summary>
    /// Allegiance of every networked entity. Neutral = jungle monsters (hostile to both players).
    /// Stored as a byte so it is cheap to put in NetworkVariables / RPC payloads.
    /// </summary>
    public enum Team : byte
    {
        None = 0,
        TeamA = 1,
        TeamB = 2,
        Neutral = 3,
    }

    public static class TeamExtensions
    {
        public static bool IsPlayable(this Team team) => team == Team.TeamA || team == Team.TeamB;

        public static Team Opponent(this Team team) => team switch
        {
            Team.TeamA => Team.TeamB,
            Team.TeamB => Team.TeamA,
            _ => Team.None,
        };

        /// <summary>Friendly fire is disabled; Neutral is hostile to both player teams but not to itself.</summary>
        public static bool IsHostileTo(this Team self, Team other)
        {
            if (self == Team.None || other == Team.None) return false;
            return self != other;
        }
    }
}
