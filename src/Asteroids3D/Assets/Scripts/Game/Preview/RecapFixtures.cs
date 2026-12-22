using System;
using System.Collections.Generic;
using System.Linq;
using Game.Runs;
using UI.Recap;
using UnityEngine;

namespace Game.Preview
{
    /// <summary>
    /// The recap's fixture contexts, built from constants: every outcome at zero, fourteen and forty
    /// kills, run outcomes with the scoreboard rank inside and outside the top five. Index order is the
    /// panel's and the sheet's order.
    /// </summary>
    public static class RecapFixtures
    {
        private static readonly string[] Chassis = { "Crimson", "Valis", "Bulwark", "Nightshade", "Vanguard", "Junker_1" };
        private static readonly int[] KillCounts = { 0, 14, 40 };
        private static readonly DateTime Ended = new(2026, 10, 1, 12, 0, 0, DateTimeKind.Utc);
        private const int SectorCount = 3;

        private static readonly (RecapOutcome outcome, int kills, bool topFive)[] Shapes =
            (from outcome in new[] { RecapOutcome.Victory, RecapOutcome.Defeat }
             from kills in KillCounts
             from topFive in new[] { true, false }
             select (outcome, kills, topFive))
            .Concat(KillCounts.Select(kills => (RecapOutcome.Extraction, kills, false))).ToArray();

        public static IReadOnlyList<string> Names { get; } = Shapes.Select(shape =>
            $"{shape.outcome} · {shape.kills} kills" + (shape.outcome == RecapOutcome.Extraction ? ""
                : $" · rank {(shape.topFive ? "3 of 7" : "9 of 9")}")).ToArray();

        public static RecapOutcomeContext Build(int index, Vector2 deathPoint)
        {
            var (outcome, killCount, topFive) = Shapes[index];
            var kills = Enumerable.Range(0, killCount).Select(i => Chassis[i % Chassis.Length]).ToArray();
            var kit = Loadout(0);
            return outcome switch
            {
                RecapOutcome.Extraction => RecapOutcomeContext.Extraction(kills, 2, 222.8f),
                RecapOutcome.Victory => RecapOutcomeContext.Victory(kills, SectorCount, SectorCount,
                    Board(topFive, new Scoreboard.Row(SectorCount, killCount, 1234f, Ended, kit)),
                    kit.chassis, kit.primary, kit.secondary),
                _ => RecapOutcomeContext.Defeat(kills, 1, SectorCount,
                    Board(topFive, new Scoreboard.Row(1, killCount, 420f, Ended, kit)), deathPoint,
                    kit.chassis, kit.primary, kit.secondary)
            };
        }

        private static LoadoutRow Loadout(int index) => new()
        {
            chassis = Chassis[index % Chassis.Length],
            shield = "Default_Shield",
            primary = (index % 4) switch { 0 => "Lasers", 1 => "TurboLasers", 2 => "Rippers", _ => "Railgun" },
            secondary = (index % 3) switch { 0 => "", 1 => "Missiles", _ => "Grenades" },
        };

        private static Scoreboard Board(bool topFive, Scoreboard.Row thisRun)
        {
            var better = topFive ? 2 : 8;
            var rows = new List<Scoreboard.Row>();
            for (var i = 0; i < better; i++)
                rows.Add(new Scoreboard.Row(SectorCount, 50 + i, 1500f + i, Ended.AddDays(-1 - i), Loadout(i + 1)));
            if (topFive)
                for (var i = 0; i < 4; i++)
                    rows.Add(new Scoreboard.Row(0, i, 100f + i, Ended.AddDays(-10 - i), Loadout(i + 3)));
            return new Scoreboard(rows, thisRun);
        }
    }
}
