using System;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Multiplayer;
using UnityEngine;

namespace DefendOrAttack.Networking
{
    /// <summary>
    /// Thin wrapper over Unity Gaming Services (Authentication + Multiplayer Sessions with Relay).
    /// Creating / joining a session also starts the NetworkManager as host / client (handled by the SDK),
    /// using whatever UnityTransport is currently assigned to NetworkConfig.NetworkTransport.
    /// </summary>
    public class SessionService
    {
        const int MaxPlayers = 2;

        ISession current;

        public bool HasSession => current != null;
        public string JoinCode => current?.Code;

        public async Task EnsureSignedInAsync()
        {
            if (UnityServices.State == ServicesInitializationState.Uninitialized)
            {
                var options = new InitializationOptions();
                options.SetProfile(BuildProfileName());
                await UnityServices.InitializeAsync(options);
            }
            else
            {
                while (UnityServices.State == ServicesInitializationState.Initializing) await Task.Yield();
            }

            if (!AuthenticationService.Instance.IsSignedIn)
                await AuthenticationService.Instance.SignInAnonymouslyAsync();
        }

        /// <returns>The join code to share with the opponent.</returns>
        public async Task<string> HostAsync()
        {
            await EnsureSignedInAsync();
            var options = new SessionOptions { MaxPlayers = MaxPlayers, IsPrivate = true }.WithRelayNetwork();
            current = await MultiplayerService.Instance.CreateSessionAsync(options);
            return current.Code;
        }

        public async Task JoinAsync(string code)
        {
            await EnsureSignedInAsync();
            current = await MultiplayerService.Instance.JoinSessionByCodeAsync(code.Trim().ToUpperInvariant());
        }

        /// <summary>Leaves (client) or deletes (host) the current session. Never throws.</summary>
        public async Task LeaveAsync()
        {
            ISession session = current;
            current = null;
            if (session == null) return;

            try
            {
                if (session.IsHost) await session.AsHost().DeleteAsync();
                else await session.LeaveAsync();
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[SessionService] Leaving session failed (ignored): {exception.Message}");
            }
        }

        /// <summary>
        /// Each editor instance (including Multiplayer Play Mode virtual players) and each build process needs its own
        /// authentication profile, otherwise every instance signs in as the same anonymous player.
        /// </summary>
        static string BuildProfileName()
        {
            string seed = Application.isEditor
                ? Application.dataPath
                : Application.dataPath + System.Diagnostics.Process.GetCurrentProcess().Id;
            uint hash = 2166136261; // FNV-1a: stable across runtimes, unlike string.GetHashCode().
            foreach (char c in seed) hash = (hash ^ c) * 16777619;
            return "p" + hash.ToString("x8");
        }
    }
}
