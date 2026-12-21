using System;
using System.Collections;
using System.Collections.Generic;
using Cameras;
using Ships;
using Substrate.Sessions;
using UnityEngine;

namespace Game.Preview
{
    /// <summary>One stretch of a subject's timeline: a timed part, then for an input hold a wait the transport paces.</summary>
    public readonly struct PreviewSpan
    {
        public string Name { get; }
        public float Seconds { get; }
        public bool WaitsForInput { get; }

        public PreviewSpan(string name, float seconds, bool waitsForInput)
        {
            Name = name;
            Seconds = seconds;
            WaitsForInput = waitsForInput;
        }
    }

    public sealed class PreviewWorld
    {
        public Session Session { get; }
        public PlayerRig Rig { get; }
        public ObserverCam Observer { get; }
        public Transform Ui { get; }
        public Transform Root { get; }
        public Action<bool> FreezeSimulation { get; }
        /// <summary>The sectors a replay loads, by the index subjects name them with.</summary>
        public IReadOnlyList<DealtSector> Sectors { get; }
        public int LoadedSector { get; set; }

        public PreviewWorld(Session session, PlayerRig rig, ObserverCam observer, Transform ui, Transform root,
            Action<bool> freezeSimulation, IReadOnlyList<DealtSector> sectors, int loadedSector)
        {
            Session = session;
            Rig = rig;
            Observer = observer;
            Ui = ui;
            Root = root;
            FreezeSimulation = freezeSimulation;
            Sectors = sectors;
            LoadedSector = loadedSector;
        }

        public IEnumerator Load(int sector)
        {
            yield return StagedMoments.ReloadSector(Session, Rig, Sectors[sector]);
            LoadedSector = sector;
        }

        public void RespawnPlayer() => Session.Units.RespawnShip(Rig.Player.Id, Session.ActiveSector.StartPoint, 0f);

        // As the player rig binds its ship, so the observer frames and zooms on it as in play.
        public void Watch(Ship ship)
        {
            Observer.SetSubject(ship.transform, ship.Rigidbody, newHull: ship, newDamage: ship.Damage, newShake: ship.Shake);
            Observer.ResumeFollow();
        }
    }

    /// <summary>
    /// A presentation module with a chosen context, hosted by <see cref="PreviewHost"/>: it names its
    /// fixtures and spans and shows its timeline on the real renderers. A subject that scrubs shows any
    /// instant; one that doesn't plays from its start, and the host re-composes it to restart, keeping
    /// its fixture. It composes its own world setup from the host's <see cref="PreviewWorld"/> and
    /// releases it on Dispose. The transport decides which instant and how long an input hold lasts;
    /// the subject never drives time.
    /// </summary>
    public interface IPreviewSubject : IDisposable
    {
        string Name { get; }
        bool Scrubs { get; }
        IReadOnlyList<string> Fixtures { get; }
        int Fixture { get; }
        void SelectFixture(int index);
        int SpanCount { get; }
        PreviewSpan Span(int index);
        IEnumerator Compose(PreviewWorld world);
        void Show(int span, float seconds, float holdSeconds);
    }
}
