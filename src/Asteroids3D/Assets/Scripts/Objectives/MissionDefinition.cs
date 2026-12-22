using System;
using System.Collections.Generic;

namespace Objectives
{
    /// <summary>
    /// A mission's step table: each step ID names the one that follows it.
    /// String IDs let two steps share a state type.
    ///
    /// An optional <see cref="FailCriteria"/> lambda is checked every tick — when it
    /// returns true the tracker transitions to the well-known "failed" step.
    /// </summary>
    public class MissionDefinition
    {
        public string InitialStep { get; }
        private readonly Dictionary<string, string> transitions;

        /// <summary>
        /// Optional predicate evaluated every tick. Returns true when the mission
        /// should fail (e.g. player is dead). Null means "never auto-fail".
        /// </summary>
        public Func<bool> FailCriteria { get; }

        public MissionDefinition(
            string initialStep,
            Dictionary<string, string> transitions,
            Func<bool> failCriteria = null)
        {
            InitialStep = initialStep;
            this.transitions = transitions;
            FailCriteria = failCriteria;
        }

        public bool TryGetNext(string current, out string next) =>
            transitions.TryGetValue(current, out next);

        /// <summary>
        /// Standard sequential single-mission flow:
        /// explore → key → extraction → extracted.
        /// Failure criteria (e.g. player death) is supplied by the caller.
        /// </summary>
        public static MissionDefinition CreateDefault(Func<bool> failCriteria = null) => new MissionDefinition(
            "explore",
            new Dictionary<string, string>
            {
                { "explore",    "key"        },
                { "key",        "extraction" },
                { "extraction", "extracted"  }
            },
            failCriteria);
    }
}
