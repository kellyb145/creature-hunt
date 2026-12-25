using System;
using System.Globalization;

namespace CreatureHunt.Core
{
    /// <summary>
    /// What a grown-up reads before the first creature is hidden. The code cannot see a stairway that was never scanned, tell
    /// a stove from a table, or know what is hot, so only the grown-up can keep children from those.
    /// </summary>
    public static class ApprovalWords
    {
        public static string For(RoomModel room, Vec3 ipad)
        {
            string below = Math.Max(0, ipad.Y - (room.FloorY ?? ipad.Y)).ToString("0.0", CultureInfo.InvariantCulture);
            return "GROWN-UP: PLEASE CHECK THIS AREA\n"
                + "Creatures hide only on the green squares. The blue line goes round the floor I chose, "
                + $"{below} m below the iPad.\n"
                + "Block off stairs, stoves, fireplaces and gates before children play.\n"
                + "If green is on a bed or a table, or close to a drop or something hot, tap Scan again.\n"
                + "If all is safe, solve the sum and then hold the button.";
        }
    }
}
