using System;
using System.Linq;

namespace Game.Dev
{
    internal static class LaunchArgs
    {
        internal static string FirstFaction(string[] args)
        {
            for (var i = 0; i < args.Length - 1; i++)
                if (string.Equals(args[i], "-firstFaction", StringComparison.OrdinalIgnoreCase)) return args[i + 1];
            return null;
        }

        internal static bool UnlockAllShips(string[] args) =>
            args.Contains("-unlock-all-ships", StringComparer.OrdinalIgnoreCase);
    }
}
