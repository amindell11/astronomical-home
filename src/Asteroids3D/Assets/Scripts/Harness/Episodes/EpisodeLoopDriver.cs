using System;
using System.Collections;
using Ships;
using UnityEngine;

namespace Harness.Episodes
{
    /// <summary>The episode ordering contract, in one place: pair-reset to the episode's poses, a fresh <see cref="EpisodeRunner"/>, then one Tick per fixed step until the runner ends the episode. The composition installs the brains before the reset, because the respawn re-inits the installed brain.</summary>
    public sealed class EpisodeLoopDriver
    {
        private readonly EpisodePair pair;
        private readonly WaitForFixedUpdate waitFixed = new();

        public Ship[] ExtraOpponents { get; }
        public EpisodeRunner Runner { get; private set; }

        public EpisodeLoopDriver(EpisodePair pair, Ship[] extraOpponents)
        {
            this.pair = pair;
            ExtraOpponents = extraOpponents;
        }

        /// <summary><paramref name="onBegin"/> fires once after the pair-reset and <paramref name="onFixedStep"/> once per fixed step after Tick — the hooks a per-step probe rides.</summary>
        public IEnumerator RunEpisode(EpisodeSpec spec, int episodeIndex, Action onBegin, Action onFixedStep)
        {
            pair.Reset(in spec, episodeIndex);
            Runner = new EpisodeRunner(pair.Agent, pair.Baseline, ExtraOpponents, spec, episodeIndex);
            onBegin();

            while (!Runner.IsDone)
            {
                yield return waitFixed;
                Runner.Tick();
                onFixedStep();
            }
        }
    }
}
