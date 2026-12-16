namespace CloseTheDeal.Net
{
    /// <summary>Active session flow for a hosted or joined game lobby.</summary>
    public enum SessionMode : byte
    {
        CustomMatch = 0,
        Matchmaking = 1
    }

    /// <summary>Shared Steam lobby metadata keys and values used across party, custom, and matchmaking lobbies.</summary>
    public static class LobbyMetadataKeys
    {
        public const string GameKey = "std_game";
        public const string GameValue = "seal_the_deal";

        public const string KindKey = "kind";
        public const string KindParty = "party";
        public const string KindCustom = "custom";
        public const string KindMatchmaking = "mm";

        public const string MatchStateKey = "mm_state";
        public const string MatchStateOpen = "open";
        public const string MatchStateInMatch = "in_match";

        public const string PartyLeaderKey = "party_leader";
        public const string PartyStateKey = "party_state";
        public const string PartyStateIdle = "idle";
        public const string PartyStateSearching = "searching";
        public const string PartyStateInMatch = "in_match";
        public const string PartyStateInCustom = "in_custom";

        public const string TargetLobbyKey = "target_lobby";
        public const string TargetModeKey = "target_mode";
        public const string TargetNonceKey = "target_nonce";
    }
}
