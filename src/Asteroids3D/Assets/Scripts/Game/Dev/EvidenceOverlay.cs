using System;
using Game.Runs;
using UI.Screens;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace Game.Dev
{
    internal sealed class EvidenceOverlay : MonoBehaviour
    {
        private const float CardWidth = 444f;
        private const float Padding = 12f;
        private static readonly Color Accent = new(.48f, .86f, .82f);
        private static readonly Color DirtyInk = new(1f, .76f, .43f);

        private GameObject card;
        private Action restart;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        private string windowTitle;
#endif

        internal static EvidenceOverlay Create(Transform parent, EvidenceSetup setup, Action restart)
        {
            var readIdentity = BuildIdentity.Source();
            if (!readIdentity(out var identity, out var failure))
                throw new InvalidOperationException(failure);

            var go = new GameObject("Evidence Overlay", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var canvas = ScreenKit.ScaledCanvas(go, CanvasScaler.ScreenMatchMode.Expand);
            canvas.sortingOrder = 110;
            go.AddComponent<GraphicRaycaster>();

            var overlay = go.AddComponent<EvidenceOverlay>();
            var shortId = setup.id.Substring(0, Math.Min(setup.id.Length, 12));
            var caption = $"{setup.label} [{shortId}]";
            overlay.restart = restart;
            overlay.Build(setup, identity, caption);
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            overlay.windowTitle = $"{caption} - {Application.productName}";
            overlay.SetPlayerWindowTitle();
#endif
            return overlay;
        }

        private void Build(EvidenceSetup setup, BuildIdentity identity, string caption)
        {
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            const float contentWidth = CardWidth - 2f * Padding;
            var box = ScreenKit.Box(transform, "Evidence card", 0f, 0f, CardWidth, 0f);
            box.anchorMin = box.anchorMax = box.pivot = new Vector2(1f, 0f);
            box.anchoredPosition = new Vector2(-14f, 14f);
            card = box.gameObject;
            ScreenKit.Fill(box, ScreenKit.Backing);
            ScreenKit.Fill(ScreenKit.Box(box, "Accent", 0f, 0f, CardWidth, 2f), Accent);

            const float titleHeight = 23f;
            var title = ScreenKit.Label(ScreenKit.Box(box, "Label and setup ID", Padding, 6f, contentWidth, titleHeight),
                caption, 18, ScreenKit.Ink, font);
            title.fontStyle = FontStyle.Bold;
            title.resizeTextForBestFit = true;
            title.resizeTextMinSize = 12;
            title.resizeTextMaxSize = 18;

            const float instructionTop = 29f;
            var instruction = ScreenKit.Label(
                ScreenKit.Box(box, "Instruction", Padding, instructionTop, contentWidth, 18f),
                setup.instruction, 14, ScreenKit.Muted, font);
            instruction.supportRichText = false;
            var instructionHeight = Mathf.Max(18f, Mathf.Ceil(instruction.preferredHeight));
            instruction.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, instructionHeight);

            var controlsTop = instructionTop + instructionHeight + 5f;
            const float buttonHeight = 24f;
            box.sizeDelta = new Vector2(CardWidth, controlsTop + buttonHeight + 8f);
            ScreenKit.Label(ScreenKit.Box(box, "Hide shortcut", Padding, controlsTop, 130f, buttonHeight),
                "F7  Hide / show", 12, ScreenKit.Muted, font);

            const float detailsHeight = 48f;
            var details = ScreenKit.Box(box, "Build details", 0f, -detailsHeight - 4f, CardWidth, detailsHeight);
            ScreenKit.Fill(details, ScreenKit.Backing);
            ScreenKit.Frame(details);
            ScreenKit.Label(ScreenKit.Box(details, "Setup ID", Padding, 4f, contentWidth, 19f),
                $"Setup  {setup.id}", 12, ScreenKit.Ink, font);
            var dirtyLabel = identity.dirty ? "Dirty" : "Clean";
            ScreenKit.Label(ScreenKit.Box(details, "Revision and status", Padding, 23f, contentWidth, 19f),
                $"Revision  {identity.commit}  ·  {dirtyLabel}", 12, identity.dirty ? DirtyInk : ScreenKit.Muted, font);
            details.gameObject.SetActive(false);

            var detailsButton = ScreenKit.Box(box, "Details", CardWidth - Padding - 190f, controlsTop, 70f, buttonHeight);
            ScreenKit.Frame(detailsButton);
            ScreenKit.Button(detailsButton, () => details.gameObject.SetActive(!details.gameObject.activeSelf));
            ScreenKit.Label(ScreenKit.Box(detailsButton, "Caption", 0f, 0f, 70f, buttonHeight),
                "Details", 12, ScreenKit.Ink, font, TextAnchor.MiddleCenter);

            var restartButton = ScreenKit.Box(box, "Restart", CardWidth - Padding - 112f, controlsTop, 112f, buttonHeight);
            ScreenKit.Fill(restartButton, new Color(.13f, .31f, .34f));
            ScreenKit.Frame(restartButton);
            ScreenKit.Button(restartButton, restart);
            ScreenKit.Label(ScreenKit.Box(restartButton, "Caption", 0f, 0f, 112f, buttonHeight),
                "Restart  F6", 13, ScreenKit.Ink, font, TextAnchor.MiddleCenter);
        }

        private void Update()
        {
            if (!Application.isFocused) return;
            var keyboard = Keyboard.current;
            if (keyboard == null) return;
            if (keyboard.f7Key.wasPressedThisFrame) card.SetActive(!card.activeSelf);
            if (keyboard.f6Key.wasPressedThisFrame) restart();
        }

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        private void OnApplicationFocus(bool focused)
        {
            if (focused && windowTitle != null) SetPlayerWindowTitle();
        }

        private void SetPlayerWindowTitle()
        {
            var processId = GetCurrentProcessId();
            var window = IntPtr.Zero;
            while ((window = FindWindowExW(IntPtr.Zero, window, "UnityWndClass", null)) != IntPtr.Zero)
            {
                GetWindowThreadProcessId(window, out var owner);
                if (owner != processId || !IsWindowVisible(window)) continue;
                if (SetWindowTextW(window, windowTitle)) return;
                break;
            }

            Debug.LogWarning("Could not set the playable evidence window title.", this);
        }

        [DllImport("kernel32.dll")]
        private static extern uint GetCurrentProcessId();

        [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern IntPtr FindWindowExW(IntPtr parent, IntPtr after, string className, string title);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr window);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern bool SetWindowTextW(IntPtr window, string title);
#endif
    }
}
