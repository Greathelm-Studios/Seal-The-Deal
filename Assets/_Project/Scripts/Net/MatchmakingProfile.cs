using UnityEngine;

namespace CloseTheDeal.Net
{
    /// <summary>Designer tuning profile for matchmaking lobby capacity and queue timing.</summary>
    [CreateAssetMenu(menuName = "Seal the Deal/Net/Matchmaking Profile", fileName = "MatchmakingProfile")]
    public sealed class MatchmakingProfile : ScriptableObject
    {
        [Header("Capacity")]
        [Tooltip("Maximum players allowed in one matchmaking lobby, host included. Higher values allow larger teams. Range: 2 to 8 players.")]
        [Range(2, 8)]
        public int MaxMatchPlayers = 8;

        [Tooltip("Maximum party size allowed to enter matchmaking together so a party fits on one firm. Higher values allow larger premades. Range: 1 to 4 players.")]
        [Range(1, 4)]
        public int MaxMatchmakingPartySize = 4;

        [Tooltip("Minimum players required in a matchmaking staging lobby before the start countdown begins. Higher values wait for fuller matches. Range: 2 to 8 players.")]
        [Range(2, 8)]
        public int MinPlayersToStart = 2;

        [Header("Timing")]
        [Tooltip("Seconds to count down before launching once the minimum player count is reached. Lower values start matches sooner. Minimum: 1 second.")]
        [Min(1f)]
        public float StartCountdownSeconds = 5f;

        [Tooltip("Seconds to count down before launching once the matchmaking lobby is completely full. Lower values start full matches sooner. Minimum: 1 second.")]
        [Min(1f)]
        public float FullLobbyCountdownSeconds = 3f;

        [Tooltip("Seconds between Steam matchmaking lobby list searches while no suitable lobby has been found. Lower values retry faster. Minimum: 1 second.")]
        [Min(1f)]
        public float SearchRetrySeconds = 4f;

        [Tooltip("Seconds spent searching before opening a new matchmaking lobby for others to join. Lower values create a lobby sooner. Minimum: 1 second.")]
        [Min(1f)]
        public float CreateFallbackSeconds = 8f;
    }
}
