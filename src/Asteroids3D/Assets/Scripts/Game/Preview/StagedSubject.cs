using System;
using System.Collections;
using System.Collections.Generic;

namespace Game.Preview
{
    /// <summary>
    /// A preview subject that plays one timeline from its start, in a replay sector it stages through
    /// <see cref="StagedMoments"/>. The host re-composes it to restart, keeping its fixture.
    /// </summary>
    public abstract class StagedSubject : IPreviewSubject
    {
        private readonly PreviewSpan timeline;

        protected StagedSubject(PreviewSpan timeline, int sector, IReadOnlyList<string> fixtures = null, int fixture = 0)
        {
            this.timeline = timeline;
            Sector = sector;
            Fixtures = fixtures ?? new[] { timeline.Name };
            SelectFixture(fixture);
        }

        protected int Sector { get; }
        protected PreviewWorld World { get; private set; }

        public string Name => timeline.Name;
        public bool Scrubs => false;
        public IReadOnlyList<string> Fixtures { get; }
        public int Fixture { get; private set; }
        public int SpanCount => 1;

        public void SelectFixture(int index)
        {
            if (index < 0 || index >= Fixtures.Count) throw new ArgumentOutOfRangeException(nameof(index));
            Fixture = index;
        }

        public PreviewSpan Span(int index) => index == 0 ? timeline : throw new ArgumentOutOfRangeException(nameof(index));

        public IEnumerator Compose(PreviewWorld world)
        {
            World = world;
            return Stage();
        }

        protected abstract IEnumerator Stage();
        public abstract void Show(int span, float seconds, float holdSeconds);
        public abstract void Dispose();
    }
}
