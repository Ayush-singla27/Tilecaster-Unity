using System;
using UnityEngine;

namespace Mahjong
{
    /// <summary>
    /// "Report a problem": opens the player's own email app with a pre-filled message to us.
    /// Nothing is sent by the game itself; the player sees the details and taps Send. Free, no server.
    /// </summary>
    public static class Report
    {
        // TODO: replace with the real support address before publishing.
        public const string Email = "tilecaster.support@example.com";

        /// <summary>Non-personal details that let us recreate the exact board. No IDs of any kind.</summary>
        public static string Details(LevelConfig level, GameState state)
        {
            string s = "Game: Tilecaster " + Application.version + "\n";
            if (level != null)
            {
                s += "Level: " + level.Number + " (" + LevelDatabase.Chapters[level.Chapter].Name + ")\n";
                s += "Board: L" + level.Number + "-" + level.Seed + "\n";
                if (state != null)
                    s += "Moves: " + state.MovesUsed + " of " + state.MoveLimit + ", tiles left: " + state.Board.Remaining +
                         ", shuffles left: " + state.Shuffles + "\n";
            }
            else s += "Level: (sent from the menu)\n";
            s += "Device: " + SystemInfo.deviceModel + "\n";
            s += "System: " + SystemInfo.operatingSystem + "\n";
            return s;
        }

        public static void OpenEmail(LevelConfig level, GameState state)
        {
            string subject = "Tilecaster problem" + (level != null ? " - Level " + level.Number : "");
            string body = "What happened?\n\n\n\n" +
                          "----------\n" +
                          "Please keep the details below. They help us recreate your board.\n" +
                          Details(level, state);
            string url = "mailto:" + Email + "?subject=" + Escape(subject) + "&body=" + Escape(body);
            Application.OpenURL(url);
        }

        static string Escape(string s) => Uri.EscapeDataString(s.Replace("\r\n", "\n").Replace("\n", "\r\n"));
    }
}
