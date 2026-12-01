using System.Collections.Generic;

namespace Game.Moments
{
    public interface IRunMoment
    {
        /// <summary>The id of the line slot that speaks for this moment.</summary>
        string Slot { get; }

        /// <summary>Named facts a line quotes as <c>{name}</c>.</summary>
        IReadOnlyDictionary<string, string> Facts { get; }
    }

    /// <summary>
    /// A moment whose raiser needs to know its line actually showed. One no longer due is dropped
    /// unshown; offered but never shown means unheard.
    /// </summary>
    public interface IHeardMoment : IRunMoment
    {
        bool StillDue { get; }

        /// <param name="readSeconds">How long the shown line holds to be read.</param>
        void Heard(float readSeconds);
    }
}
