using System;

namespace Game.Dev
{
    internal static class LaunchArgs
    {
        internal static string FirstFaction(string[] args) => Value(args, "-firstFaction");

        internal static bool UnlockAllShips(string[] args) => Has(args, "-unlock-all-ships");

        internal static string Value(string[] args, string flag)
        {
            for (var i = 0; i < args.Length - 1; i++)
                if (string.Equals(args[i], flag, StringComparison.OrdinalIgnoreCase)) return args[i + 1];
            return null;
        }

        internal static bool Has(string[] args, string flag)
        {
            for (var i = 0; i < args.Length; i++)
                if (string.Equals(args[i], flag, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }
    }
}
