using System;
using System.Collections;
using Cameras;
using Ships;
using Substrate;
using UnityEngine;

namespace Game.CloseUps
{
    /// <summary>
    /// Shows the player a rival: time slows while the flight camera pans and zooms onto the ship, holds, then
    /// eases back to the player as time speeds up. Every step runs on unscaled time. A ship that goes away cuts
    /// the hold short; a cancel ends at once. Either way the camera goes back to following and the slow closes.
    /// </summary>
    internal static class CloseUp
    {
        public static IEnumerator Run(CloseUpFeel feel, ObserverCam observer, Transform player, Ship ship,
            ClockStops.Token slow, Func<bool> cancelled)
        {
            var startCenter = GamePlane.WorldPointToPlane(observer.transform.position);
            var startSize = observer.Cam.orthographicSize;
            var at = startCenter;
            try
            {
                for (var t = 0f; t < feel.easeInSeconds; t += Time.unscaledDeltaTime)
                {
                    if (cancelled()) yield break;
                    if (!Present(ship)) break;
                    at = GamePlane.WorldPointToPlane(ship.transform.position);
                    var k = Ease(t / feel.easeInSeconds);
                    Frame(observer, Vector2.Lerp(startCenter, at, k), Mathf.Lerp(startSize, feel.closeSize, k));
                    slow.Scale = Mathf.Lerp(1f, feel.slowScale, k);
                    yield return null;
                }

                for (var t = 0f; t < feel.holdSeconds && Present(ship); t += Time.unscaledDeltaTime)
                {
                    if (cancelled()) yield break;
                    at = GamePlane.WorldPointToPlane(ship.transform.position);
                    Frame(observer, at, feel.closeSize);
                    slow.Scale = feel.slowScale;
                    yield return null;
                }

                var fromSize = observer.Cam.orthographicSize;
                var fromScale = slow.Scale;
                for (var t = 0f; t < feel.easeOutSeconds; t += Time.unscaledDeltaTime)
                {
                    if (cancelled() || !player) yield break;
                    var k = Ease(t / feel.easeOutSeconds);
                    var playerAt = GamePlane.WorldPointToPlane(player.position);
                    Frame(observer, Vector2.Lerp(at, playerAt, k), Mathf.Lerp(fromSize, startSize, k));
                    slow.Scale = Mathf.Lerp(fromScale, 1f, k);
                    yield return null;
                }
            }
            finally
            {
                slow.Dispose();
                observer.SetManualCenter(null);
                observer.SetManualZoom(null);
                observer.ResumeFollow();
            }
        }

        private static bool Present(Ship ship) => ship && ship.gameObject.activeInHierarchy;

        private static void Frame(ObserverCam observer, Vector2 center, float size)
        {
            observer.SetManualCenter(center);
            observer.SetManualZoom(size);
        }

        private static float Ease(float t) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));
    }
}
