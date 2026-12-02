using System.Collections.Generic;
using DefendOrAttack.Core;
using UnityEngine;

namespace DefendOrAttack.Data
{
    /// <summary>
    /// Central registry of data and network prefabs. Lives at Resources/GameDatabase so any system can reach it
    /// without scene wiring. Generated and populated by "Defend or Attack > Setup > 2. Build Content".
    /// </summary>
    [CreateAssetMenu(fileName = "GameDatabase", menuName = "Defend or Attack/Game Database")]
    public class GameDatabase : ScriptableObject
    {
        const string ResourcePath = "GameDatabase";
        static GameDatabase instance;

        public static GameDatabase Instance
        {
            get
            {
                if (instance == null) instance = Resources.Load<GameDatabase>(ResourcePath);
                if (instance == null) Debug.LogError("[GameDatabase] Missing Resources/GameDatabase.asset. Run 'Defend or Attack > Setup > 2. Build Content'.");
                return instance;
            }
        }

        [Header("Characters")]
        public List<CharacterDefinition> characters = new();

        [Header("Network Prefabs")]
        public GameObject matchSessionPrefab;
        public GameObject playerCharacterPrefab;
        public GameObject mainBasePrefab;

        [Header("Team Colors")]
        public Color teamAColor = new(0.15f, 0.75f, 0.85f);
        public Color teamBColor = new(0.95f, 0.45f, 0.15f);

        [Header("Match Rules")]
        [Min(0)] public float countdownSeconds = 3f;
        [Min(0)] public float matchEndSeconds = 10f;
        [Min(1)] public float mainBaseMaxHealth = 5000f;

        public CharacterDefinition GetCharacter(CharacterRole role)
        {
            foreach (CharacterDefinition definition in characters)
                if (definition != null && definition.role == role) return definition;
            return null;
        }

        public Color TeamColor(Team team) => team switch
        {
            Team.TeamA => teamAColor,
            Team.TeamB => teamBColor,
            _ => Color.white,
        };
    }
}
