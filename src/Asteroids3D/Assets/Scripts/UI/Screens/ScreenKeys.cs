using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace UI.Screens
{
    /// <summary>The keys and pad buttons one screen answers to, live until the screen is destroyed.</summary>
    internal sealed class ScreenKeys : MonoBehaviour
    {
        private static readonly string[] PickKeys = { "<Keyboard>/1", "<Keyboard>/2", "<Keyboard>/3" };
        private static readonly string[] PickPadButtons =
            { "<Gamepad>/buttonWest", "<Gamepad>/buttonNorth", "<Gamepad>/buttonEast" };

        private readonly List<InputAction> actions = new();

        internal void Listen(string name, Action pressed, params string[] bindings)
        {
            var action = new InputAction(name, InputActionType.Button);
            foreach (var path in bindings) action.AddBinding(path);
            action.performed += _ => pressed();
            action.Enable();
            actions.Add(action);
        }

        internal void ListenForPick(int offers, Action<int> pick, Action skip)
        {
            for (var i = 0; i < offers; i++)
            {
                var index = i;
                Listen($"Pick{i + 1}", () => pick(index), PickKeys[i], PickPadButtons[i]);
            }
            Listen("Skip", skip, "<Keyboard>/escape", "<Gamepad>/buttonSouth");
        }

        private void OnDestroy()
        {
            foreach (var action in actions) action.Dispose();
        }
    }
}
