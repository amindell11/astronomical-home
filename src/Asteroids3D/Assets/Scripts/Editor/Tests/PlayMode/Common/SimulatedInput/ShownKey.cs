#if UNITY_EDITOR
using System;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace Tests.PlayMode.Common.SimulatedInput
{
    public static class ShownKey
    {
        /// <summary>The key a name printed on screen stands for; throws on a name no key has.</summary>
        public static KeyControl On(Keyboard keyboard, string shown) =>
            keyboard[shown == "ESC" ? Key.Escape : (Key)Enum.Parse(typeof(Key), shown, ignoreCase: true)];
    }
}
#endif
