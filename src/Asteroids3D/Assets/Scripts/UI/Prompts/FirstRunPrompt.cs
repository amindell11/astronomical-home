using System;
using Game.Player;
using Ships.Command;
using UnityEngine;

namespace UI.Prompts
{
    public enum KeyHint { Thrust, Aim, Strafe, Keystone, Primary, Secondary, Reload }

    public sealed class FirstRunPrompt : MonoBehaviour
    {
        private const float FadeSeconds = .3f;
        private const float BottomY = 90f;
        private const float AimTravelPixels = 60f;

        private CanvasGroup group;
        private Func<bool> used;
        private Func<bool> dismissed;
        private Func<bool> waiting;
        private bool fading;
        private float fadeElapsed;

        public static FirstRunPrompt Show(Transform parent, Font keyFont, Font wordFont, Material textMaterial,
            KeyHint hint, string keystone, IWeaponReadouts weapons, IFlightInput input, Func<bool> dismissed,
            Func<bool> waiting, Sprite keystoneIcon = null)
        {
            Check(input, dismissed, waiting);
            var (key, action, verb) = Label(hint, keystone, weapons);
            var icon = hint switch
            {
                KeyHint.Primary => weapons?.Icon(WeaponSlot.Primary),
                KeyHint.Secondary => weapons?.Icon(WeaponSlot.Secondary),
                KeyHint.Keystone => keystoneIcon,
                _ => null,
            };
            return Create(parent, keyFont, wordFont, textMaterial, key, action, BottomY,
                UsedProbe(hint, input), dismissed, waiting, verb, icon);
        }

        public static Func<bool> UsedProbe(KeyHint hint, IFlightInput input)
        {
            if (input == null) throw new ArgumentNullException(nameof(input));
            return hint switch
            {
                KeyHint.Thrust => () => input.Thrust != 0f,
                KeyHint.Aim => Aimed(input),
                KeyHint.Strafe => () => input.Strafe != 0f,
                KeyHint.Keystone => () => input.BoostDown,
                KeyHint.Primary => () => input.PrimaryFire,
                KeyHint.Secondary => () => input.SecondaryFire,
                KeyHint.Reload => () => input.PrimaryReload,
                _ => throw new ArgumentOutOfRangeException(nameof(hint), hint, $"No used probe for hint '{hint}'."),
            };
        }

        private static (string key, string action, string verb) Label(KeyHint hint, string keystone,
            IWeaponReadouts weapons) => hint switch
        {
            KeyHint.Thrust => ("W/S", "THRUST", "PRESS"),
            KeyHint.Aim => ("MOUSE", "AIM", "MOVE"),
            KeyHint.Strafe => ("A/D", "STRAFE", "PRESS"),
            KeyHint.Keystone => ("SPACE", (keystone ?? "").ToUpperInvariant(), "PRESS"),
            KeyHint.Primary => ("LMB", Fire(weapons, WeaponSlot.Primary), "PRESS"),
            KeyHint.Secondary => ("RMB", Fire(weapons, WeaponSlot.Secondary), "PRESS"),
            KeyHint.Reload => ("R", "RELOAD", "PRESS"),
            _ => throw new ArgumentOutOfRangeException(nameof(hint), hint, $"No chip for hint '{hint}'."),
        };

        private static string Fire(IWeaponReadouts weapons, WeaponSlot slot) =>
            weapons == null
                ? throw new ArgumentNullException(nameof(weapons))
                : $"FIRE {weapons.DisplayName(slot)}".ToUpperInvariant();

        private static void Check(IFlightInput input, Func<bool> dismissed, Func<bool> waiting)
        {
            if (input == null) throw new ArgumentNullException(nameof(input));
            if (dismissed == null) throw new ArgumentNullException(nameof(dismissed));
            if (waiting == null) throw new ArgumentNullException(nameof(waiting));
        }

        // Disabled flight controls read the aim as zero, so the start point waits for a live reading.
        private static Func<bool> Aimed(IFlightInput input)
        {
            Vector2? from = null;
            return () =>
            {
                var at = input.AimScreenPoint;
                if (at == Vector2.zero) return false;
                from ??= at;
                return (at - from.Value).sqrMagnitude >= AimTravelPixels * AimTravelPixels;
            };
        }

        private static FirstRunPrompt Create(Transform parent, Font keyFont, Font wordFont, Material textMaterial,
            string key, string action, float bottomY, Func<bool> used, Func<bool> dismissed, Func<bool> waiting,
            string verb = "PRESS", Sprite icon = null)
        {
            var line = KeyPrompt.Create(parent, keyFont, wordFont, textMaterial, key, action.ToUpperInvariant(), verb, icon);
            line.name = "FirstRunPrompt";
            var rect = (RectTransform)line.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, 0f);
            rect.pivot = new Vector2(.5f, 0f);
            rect.anchoredPosition = new Vector2(0f, bottomY);

            var prompt = line.gameObject.AddComponent<FirstRunPrompt>();
            prompt.group = line.gameObject.AddComponent<CanvasGroup>();
            prompt.used = used;
            prompt.dismissed = dismissed;
            prompt.waiting = waiting;
            prompt.group.alpha = waiting() ? 0f : 1f;
            return prompt;
        }

        private void Update()
        {
            if (Time.timeScale == 0f) return;
            if (!fading)
            {
                var done = used() || dismissed();
                if (waiting())
                {
                    group.alpha = 0f;
                    if (done) Destroy(gameObject);
                    return;
                }
                if (done) fading = true;
            }
            if (fading)
            {
                fadeElapsed += Time.deltaTime;
                group.alpha = 1f - Mathf.Clamp01(fadeElapsed / FadeSeconds);
                if (group.alpha == 0f) Destroy(gameObject);
                return;
            }
            group.alpha = 1f;
        }
    }
}
