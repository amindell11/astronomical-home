using System;
using System.Collections.Generic;
using Game.Runs;
using Substrate.Sectors.Elements;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Dev
{
    /// <summary>
    /// The dev keys of a build launched with -playLab.
    /// </summary>
    internal sealed class PlayLab : MonoBehaviour
    {
        private readonly List<InputAction> actions = new();
        private RunRecordStore store;
        private BuildIdentity identity;
        private WaveDirector director;
        private string faction;
        private int sector;
        private string status = "";
        private GUIStyle style;

        internal static PlayLab Create(Transform parent, RunRecordStore store, BuildIdentity identity)
        {
            var go = new GameObject("PlayLab");
            go.transform.SetParent(parent, false);
            var lab = go.AddComponent<PlayLab>();
            lab.store = store;
            lab.identity = identity;
            lab.BindKeys();
            return lab;
        }

        internal void Enter(WaveDirector director, string faction, int sector)
        {
            this.director = director;
            this.faction = faction;
            this.sector = sector;
        }

        internal void Leave() => director = null;

        private void OnDestroy()
        {
            foreach (var action in actions) action.Dispose();
            actions.Clear();
        }

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;
            if (style == null) style = new GUIStyle(GUI.skin.label) { fontSize = 14 };
            GUI.Label(new Rect(8f, 8f, Screen.width - 16f, 48f), Overlay(), style);
        }

        private void BindKeys()
        {
            for (var rating = 1; rating <= 5; rating++)
            {
                var scored = rating;
                Listen("Rate" + scored, () => Rate(scored), "<Keyboard>/f" + scored);
            }

            Listen("SendWave", SendWave, "<Keyboard>/f6");
        }

        private void Listen(string name, Action onPerformed, string binding)
        {
            var action = new InputAction(name, InputActionType.Button, binding);
            action.performed += _ => onPerformed();
            action.Enable();
            actions.Add(action);
        }

        private void Rate(int rating)
        {
            if (!director || director.LatestCall == null)
            {
                status = "no wave play to rate";
                return;
            }

            var call = director.LatestCall;
            var play = call.Play.name;
            var saved = store.AppendPlayFeedback(PlayFeedback.Of(DateTime.UtcNow, sector, faction, play,
                call.Stage.ToString(), call.Mirror, call.Flying, rating, JsonUtility.ToJson(call.Play), identity));
            status = saved ? "rated " + play + " " + rating + "/5" : "rating not saved";
        }

        private void SendWave()
        {
            if (!director)
            {
                status = "no room for a wave";
                return;
            }

            status = director.SendWaveNow() ? "wave sent" : "no room for a wave";
        }

        private string Overlay()
        {
            var line = CurrentPlay();
            if (status.Length > 0) line += "  " + status;
            return "PLAY LAB  F1-F5 rate  F6 send wave\n" + line;
        }

        private string CurrentPlay()
        {
            if (!director) return "no wave play";
            var call = director.LatestCall;
            if (call == null) return "no wave play";
            var mirror = (call.Mirror < 0 ? "" : "+") + call.Mirror;
            return call.Play.name + "  " + call.Stage + "  mirror " + mirror + "  minions " + call.Flying;
        }
    }
}
