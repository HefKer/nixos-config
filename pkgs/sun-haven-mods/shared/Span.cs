// Compiled into each mod: how long something takes, worded like the game's recipe list.
using System;
using System.Globalization;

namespace Shared
{
    internal static class Span
    {
        // 15 minutes, 1.5 hours.
        internal static string Text(float minutes)
        {
            var whole = Math.Max(1, (int)Math.Ceiling(minutes - 0.01f));
            if (whole < 60) return whole + (whole == 1 ? " minute" : " minutes");
            var hours = (whole / 60f).ToString("0.#", CultureInfo.InvariantCulture);
            return hours + (hours == "1" ? " hour" : " hours");
        }
    }
}
