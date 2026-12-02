using System.Text;
using UnityEngine;

namespace DefendOrAttack.Core
{
    /// <summary>Local (non-networked) player profile. Persisted in PlayerPrefs.</summary>
    public static class LocalProfile
    {
        const string NicknameKey = "DoA.Nickname";
        public const int MaxNicknameLength = 16;

        public static string Nickname
        {
            get
            {
                string stored = PlayerPrefs.GetString(NicknameKey, string.Empty);
                return string.IsNullOrWhiteSpace(stored) ? DefaultNickname() : stored;
            }
            set
            {
                PlayerPrefs.SetString(NicknameKey, Sanitize(value));
                PlayerPrefs.Save();
            }
        }

        /// <summary>Trims, strips control / markup characters, clamps length, and falls back to a default.</summary>
        public static string Sanitize(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return DefaultNickname();

            var builder = new StringBuilder(MaxNicknameLength);
            foreach (char c in raw.Trim())
            {
                if (char.IsControl(c) || c == '<' || c == '>') continue;
                builder.Append(c);
                if (builder.Length >= MaxNicknameLength) break;
            }

            return builder.Length == 0 ? DefaultNickname() : builder.ToString();
        }

        static string DefaultNickname() => "Player" + Random.Range(1000, 9999);
    }
}
