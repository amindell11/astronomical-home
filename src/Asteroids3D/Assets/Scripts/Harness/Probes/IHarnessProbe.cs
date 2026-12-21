using System;
using System.Collections.Generic;
using Ships;
using Harness.Episodes;

namespace Harness.Probes
{
    /// <summary>What a probe is handed at the start of each episode in a block.</summary>
    public readonly struct ProbeContext
    {
        public readonly EpisodePair pair;
        public readonly EpisodeSpec spec;
        public readonly int episodeIndex;
        public readonly string opponentLabel;
        public readonly Ship[] extraOpponents;

        public ProbeContext(EpisodePair pair, in EpisodeSpec spec, int episodeIndex, string opponentLabel,
            Ship[] extraOpponents)
        {
            this.pair = pair;
            this.spec = spec;
            this.episodeIndex = episodeIndex;
            this.opponentLabel = opponentLabel;
            this.extraOpponents = extraOpponents;
        }
    }

    /// <summary>A run-scoped instrument selected by name (see <see cref="HarnessProbes"/>): the host drives one Begin/Sample*/End cycle per episode and appends the returned row, then the lane client asks for the run's summary sidecar.</summary>
    public interface IHarnessProbe : IDisposable
    {
        string Name { get; }
        void Begin(in ProbeContext context);
        void Sample();
        /// <summary>The episode's JSONL row; the host owns where it lands.</summary>
        string End(in EpisodeResult result);
        void Summarize(string summaryPath);
    }

    /// <summary>Where one probe's artifacts landed, carried by the run summary.</summary>
    [Serializable]
    public struct ProbeArtifacts
    {
        public string name;
        public string jsonl;
        public string summary;
    }

    /// <summary>The probe name registry behind RL_HARNESS_PROBES.</summary>
    public static class HarnessProbes
    {
        private static readonly Dictionary<string, Func<IHarnessProbe>> Factories = new()
        {
            [MatrixProbe.ProbeName] = () => new MatrixProbe(),
        };

        public static string RegisteredNames => string.Join(", ", Factories.Keys);

        public static bool IsRegistered(string name) => Factories.ContainsKey(name);

        public static IHarnessProbe Create(string name) => Factories[name]();
    }
}
