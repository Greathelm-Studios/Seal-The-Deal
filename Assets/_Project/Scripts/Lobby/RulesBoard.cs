using System.Text;
using CloseTheDeal.FloorRace;
using TMPro;
using UnityEngine;

namespace CloseTheDeal.Lobby
{
    /// <summary>The house rules board in reception: shows the match values everyone will play by. Read-only. Design: docs/systems/LOBBY.md.</summary>
    public sealed class RulesBoard : MonoBehaviour
    {
        [Tooltip("The match values the board shows. Change them on this asset, not on the board.")]
        [SerializeField] FloorRaceProfile _match;

        [Tooltip("The lobby's own rules, for the line about uneven firms.")]
        [SerializeField] LobbyRules _lobby;

        [Tooltip("The text on the board. Rewritten once when the scene loads.")]
        [SerializeField] TMP_Text _text;

        void Start()
        {
            if (_text == null)
                return;

            var lines = new StringBuilder();
            if (_match != null)
            {
                if (_match.Floors != null)
                    lines.Append("Floors to the manager's office:  ").Append(_match.Floors.FloorCount).Append('\n');
                lines.Append("Head start without the briefcase:  ").Append(_match.HeadStartSeconds.ToString("0.#")).Append(" s\n");
                lines.Append("Weapons and gadgets per floor:  ").Append(_match.LootPerFloor).Append('\n');
                lines.Append("Firm returns after a wipe in:  ").Append(_match.WipeRespawnSeconds.ToString("0.#")).Append(" s\n");
                lines.Append("Cash per floor taken:  ").Append(_match.CashPerFloor).Append('\n');
            }
            if (_lobby != null)
                lines.Append("Firms may be uneven by:  ").Append(_lobby.MaxImbalance).Append(_lobby.MaxImbalance == 1 ? " player" : " players");

            _text.text = lines.ToString();
        }
    }
}
