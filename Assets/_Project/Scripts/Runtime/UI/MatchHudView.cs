using System.Collections;
using DefendOrAttack.Core;
using DefendOrAttack.Data;
using DefendOrAttack.Gameplay;
using DefendOrAttack.Networking;
using UnityEngine;
using UnityEngine.UI;

namespace DefendOrAttack.UI
{
    /// <summary>
    /// Match-flow HUD: identity line, base HP, countdown "3, 2, 1, GO!", and the victory / defeat screen.
    /// Base HP is event-driven; only the countdown / return timers tick per frame.
    /// </summary>
    public class MatchHudView : MonoBehaviour
    {
        [SerializeField] Text identityText;
        [SerializeField] Text friendlyBaseText;
        [SerializeField] Text enemyBaseText;
        [SerializeField] Text centerText;

        [Header("Match End")]
        [SerializeField] GameObject matchEndPanel;
        [SerializeField] Text matchEndTitle;
        [SerializeField] Text matchEndDetail;

        [Header("Feel")]
        [SerializeField, Min(0)] float goDisplaySeconds = 1f;
        [SerializeField, Range(0.05f, 1f)] float matchEndSlowMotionScale = 0.3f;
        [SerializeField, Min(0)] float matchEndSlowMotionSeconds = 0.5f;

        MatchSession session;
        float goShownUntil;

        void Start()
        {
            matchEndPanel.SetActive(false);
            centerText.text = string.Empty;

            MainBase.Registered += OnBaseRegistered;
            foreach (Team team in new[] { Team.TeamA, Team.TeamB })
            {
                MainBase existing = MainBase.ForTeam(team);
                if (existing != null) OnBaseRegistered(existing);
            }

            MatchSession.Spawned += Bind;
            if (MatchSession.Instance != null) Bind(MatchSession.Instance);
        }

        void OnDestroy()
        {
            MainBase.Registered -= OnBaseRegistered;
            MatchSession.Spawned -= Bind;
            if (session != null) session.PhaseChanged -= OnPhaseChanged;
        }

        void Bind(MatchSession target)
        {
            if (session != null) session.PhaseChanged -= OnPhaseChanged;
            session = target;
            session.PhaseChanged += OnPhaseChanged;
            RefreshIdentity();
            OnPhaseChanged();

            // Bases may have registered before the local team was known; re-sort them into friendly / enemy.
            foreach (Team team in new[] { Team.TeamA, Team.TeamB })
            {
                MainBase existing = MainBase.ForTeam(team);
                if (existing != null) UpdateBaseText(existing, existing.Health.Current, existing.Health.Max);
            }
        }

        void RefreshIdentity()
        {
            if (session == null || !session.TryGetLocalSlot(out PlayerSlot slot)) return;
            CharacterDefinition definition = GameDatabase.Instance.GetCharacter(slot.Role);
            string roleName = definition != null ? definition.displayName : slot.Role.ToString();
            identityText.text = $"{slot.Nickname}  ·  {roleName}  ·  {(slot.Team == Team.TeamA ? "Team A" : "Team B")}";
        }

        void OnBaseRegistered(MainBase mainBase)
        {
            mainBase.Health.HealthChanged += (current, max) => UpdateBaseText(mainBase, current, max);
            UpdateBaseText(mainBase, mainBase.Health.Current, mainBase.Health.Max);
        }

        void UpdateBaseText(MainBase mainBase, float current, float max)
        {
            if (this == null) return;
            Team localTeam = session != null ? session.LocalTeam : Team.None;
            bool friendly = mainBase.Team == localTeam;
            Text target = friendly ? friendlyBaseText : enemyBaseText;
            target.text = $"{(friendly ? "Your Base" : "Enemy Base")}: {current:0} / {max:0}";
        }

        void OnPhaseChanged()
        {
            if (session == null) return;
            RefreshIdentity();

            switch (session.Phase)
            {
                case MatchPhase.InGame:
                    goShownUntil = Time.unscaledTime + goDisplaySeconds;
                    break;
                case MatchPhase.MatchEnd:
                    ShowMatchEnd();
                    break;
            }
        }

        void ShowMatchEnd()
        {
            bool won = session.Winner == session.LocalTeam;
            bool forfeit = session.EndReason == MatchEndReason.Forfeit;
            matchEndTitle.text = won ? (forfeit ? "VICTORY BY FORFEIT" : "VICTORY") : "DEFEAT";
            matchEndTitle.color = won ? new Color(1f, 0.85f, 0.3f) : new Color(0.9f, 0.25f, 0.25f);
            matchEndPanel.SetActive(true);
            StartCoroutine(SlowMotion());
        }

        IEnumerator SlowMotion()
        {
            // Local-only visual slow motion (approved change: never alters server simulation timing).
            Time.timeScale = matchEndSlowMotionScale;
            yield return new WaitForSecondsRealtime(matchEndSlowMotionSeconds);
            Time.timeScale = 1f;
        }

        void Update()
        {
            if (session == null || !session.IsSpawned) return;

            switch (session.Phase)
            {
                case MatchPhase.Loading:
                    centerText.text = "Loading...";
                    break;
                case MatchPhase.Countdown:
                    centerText.text = Mathf.CeilToInt((float)session.SecondsRemaining).ToString();
                    break;
                case MatchPhase.InGame:
                    centerText.text = Time.unscaledTime < goShownUntil ? "GO!" : string.Empty;
                    break;
                case MatchPhase.MatchEnd:
                    centerText.text = string.Empty;
                    matchEndDetail.text = $"Returning to main menu in {Mathf.CeilToInt((float)session.SecondsRemaining)}...";
                    break;
            }
        }
    }
}
