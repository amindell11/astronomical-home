using System;

namespace Game.Dev
{
    internal static class LaunchArgs
    {
        internal static string FirstFaction(string[] args)
        {
            for (var i = 0; i < args.Length - 1; i++)
                if (args[i] == "-firstFaction") return args[i + 1];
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
