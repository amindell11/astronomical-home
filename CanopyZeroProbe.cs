using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;
using Game;
using UI.Hangar.Hardware;
using UI.Hangar.Selection;
using UI.Projection;
using UI.Screens;
using UnityEngine;
using UnityEngine.Rendering;

namespace Scratch.CanopyZeroProbe
{
    /// <summary>
    /// Times the live flight canopy in a Development player. Idle unless launched with
    /// -canopyZeroProbe and an output path. Drives title, hangar, and the real sector,
    /// then swaps that canopy pass's shader between the shipped candidate and the
    /// Resources baseline while FrameTimingManager records whole frames.
    /// </summary>
    public sealed class CanopyZeroProbe : MonoBehaviour
    {
        private const string Flag = "-canopyZeroProbe";
        private const string CandidateShaderName = "Hidden/UI/CanopyProjection";
        private const string BaselineShaderName = "Hidden/Scratch/CanopyZeroProbeBaseline";
        private const string BaselineResource = "Scratch/CanopyZeroProbe/CanopyZeroProbeBaseline";
        private const string QualityName = "High Fidelity";
        private const int ScreenWidth = 3840;
        private const int ScreenHeight = 2160;
        private const float FrozenTimeScale = 0.001f;
        private const int BlockCount = 4;
        private const int WarmupFrames = 120;
        private const int EdgeDiscard = 8;
        private const int SamplesPerSegment = 40;
        private const int SampleFrameBudget = 80;
        private const int SettleFrames = 30;
        private const double FlightDeadlineSeconds = 600d;
        private const double MeasureDeadlineSeconds = 300d;
        private const double FeatureDeadlineSeconds = 5d;
        private const double EnvironmentGraceSeconds = 2d;

        private static bool started;

        private readonly FrameTiming[] timings = new FrameTiming[64];
        private readonly List<Sample> samples = new List<Sample>();
        private readonly HashSet<ulong> closed = new HashSet<ulong>();

        private string outputPath;
        private string status = "fail";
        private string reason = "probe ended without a result";
        private string fault;
        private bool finished;
        private bool chosePlay;
        private bool sawTitle;
        private bool sawHangar;
        private bool sawSelection;
        private bool launchCalled;
        private bool sawSector;
        private bool sawCanopy;
        private bool sawGpu;
        private int missingStamp;
        private CanopyState lastState = CanopyState.Base;
        private GameHost host;
        private CanopyProjection projection;
        private Material material;
        private Shader candidate;
        private Shader baseline;
        private float priorScale = 1f;
        private bool froze;
        private double measureDeadline;
        private int segmentRecorded;
        private int segmentDiscarded;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Activate()
        {
            if (started) return;
            var path = ReadPath(Environment.GetCommandLineArgs());
            if (path == null) return;
            started = true;
            var probeObject = new GameObject(nameof(CanopyZeroProbe));
            probeObject.hideFlags = HideFlags.HideAndDontSave;
            DontDestroyOnLoad(probeObject);
            probeObject.AddComponent<CanopyZeroProbe>().outputPath = path;
        }

        private static string ReadPath(string[] args)
        {
            for (var i = 0; i < args.Length; i++)
            {
                if (!string.Equals(args[i], Flag, StringComparison.Ordinal)) continue;
                if (i + 1 >= args.Length || string.IsNullOrWhiteSpace(args[i + 1]) || args[i + 1][0] == '-')
                    return string.Empty;
                return args[i + 1];
            }

            return null;
        }

        private void Start() => StartCoroutine(Run());

        private IEnumerator Run()
        {
            if (string.IsNullOrWhiteSpace(outputPath))
            {
                Finish("fail", "-canopyZeroProbe needs an output path", 1);
                yield break;
            }

            QualitySettings.SetQualityLevel(Array.IndexOf(QualitySettings.names, QualityName), true);
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            OnDemandRendering.renderFrameInterval = 1;
            Screen.SetResolution(ScreenWidth, ScreenHeight, FullScreenMode.FullScreenWindow);
            var flightDeadline = Now + FlightDeadlineSeconds;
            while (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null && Now < flightDeadline)
                yield return null;

            var environment = EnvironmentFailure();
            var grace = Now + EnvironmentGraceSeconds;
            while (environment != null && Now < grace)
            {
                yield return null;
                environment = EnvironmentFailure();
            }

            if (environment != null)
            {
                Finish("fail", environment, 1);
                yield break;
            }

            var featureDeadline = Now + FeatureDeadlineSeconds;
            while (!FrameTimingManager.IsFeatureEnabled() && Now < featureDeadline)
            {
                FrameTimingManager.CaptureFrameTimings();
                yield return null;
            }
            if (!FrameTimingManager.IsFeatureEnabled())
            {
                Finish("fail", "GPU timing feature unavailable", 1);
                yield break;
            }

            while (!finished && Now < flightDeadline)
            {
                AdvanceLaunch();
                if (fault != null)
                {
                    Finish("fail", fault, 1);
                    yield break;
                }

                var flight = FlightProjection();
                if (fault != null)
                {
                    Finish("fail", fault, 1);
                    yield break;
                }

                if (flight)
                {
                    if (!Prepare(flight)) yield break;
                    yield return Measure();
                    yield break;
                }

                yield return null;
            }

            if (!finished) Finish("fail", LaunchFailure(), 1);
        }

        private void AdvanceLaunch()
        {
            if (!chosePlay)
            {
                var titles = UnityEngine.Object.FindObjectsByType<TitleScreen>(
                    FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                if (titles.Length > 1)
                {
                    fault = "more than one title screen";
                    return;
                }

                if (titles.Length == 1)
                {
                    sawTitle = true;
                    if (titles[0].Choice.HasValue && titles[0].Choice.Value != TitleScreen.Option.Play)
                    {
                        fault = "title choice is " + titles[0].Choice.Value + ", required Play";
                        return;
                    }

                    titles[0].Choose(TitleScreen.Option.Play);
                    chosePlay = true;
                }
            }

            if (launchCalled) return;
            var consoles = UnityEngine.Object.FindObjectsByType<HangarConsole>(
                FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            if (consoles.Length > 1)
            {
                fault = "more than one hangar console";
                return;
            }

            if (consoles.Length != 1) return;
            sawHangar = true;
            var selection = SelectionOf(consoles[0]);
            if (fault != null) return;
            if (selection == null) return;
            sawSelection = true;
            if (!selection.CanLaunch)
            {
                fault = "hangar selection cannot launch";
                return;
            }

            try
            {
                consoles[0].Launch();
            }
            catch (Exception error)
            {
                fault = "hangar launch failed: " + error.Message;
                return;
            }

            launchCalled = true;
        }

        private CanopyProjection FlightProjection()
        {
            if (!host)
            {
                var hosts = UnityEngine.Object.FindObjectsByType<GameHost>(
                    FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                if (hosts.Length > 1)
                {
                    fault = "more than one game host";
                    return null;
                }

                if (hosts.Length == 1) host = hosts[0];
            }

            if (!host || host.ActiveSector == null) return null;
            sawSector = true;
            var projections = UnityEngine.Object.FindObjectsByType<CanopyProjection>(
                FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            CanopyProjection found = null;
            foreach (var candidateProjection in projections)
            {
                if (!candidateProjection.isActiveAndEnabled) continue;
                var live = MaterialOf(candidateProjection);
                if (fault != null) return null;
                if (!live) continue;
                if (found)
                {
                    fault = "more than one active canopy";
                    return null;
                }

                found = candidateProjection;
            }

            if (!found) return null;
            sawCanopy = true;
            lastState = found.ActiveState;
            var camera = found.Camera;
            if (!camera || camera.pixelWidth <= 0 || camera.pixelHeight <= 0) return null;
            if (camera.pixelWidth != ScreenWidth || camera.pixelHeight != ScreenHeight)
            {
                fault = "flight frame is " + camera.pixelWidth + "x" + camera.pixelHeight + ", required 3840x2160";
                return null;
            }

            if (!found.PersonalityEnabled || !found.Profile || !found.Profile.personalityEnabled || !found.EffectsEnabled)
            {
                fault = "canopy personality or effects are off";
                return null;
            }

            if (found.ActiveState == CanopyState.Base && found.Settings.glassDistortion != 0f)
            {
                fault = "glass distortion is " +
                        found.Settings.glassDistortion.ToString("R", CultureInfo.InvariantCulture) + ", required 0";
                return null;
            }

            if (found.ActiveState != CanopyState.Base) return null;
            return found;
        }

        private bool Prepare(CanopyProjection flight)
        {
            projection = flight;
            material = MaterialOf(flight);
            if (fault != null)
            {
                Finish("fail", fault, 1);
                return false;
            }

            if (!material)
            {
                Finish("fail", "flight canopy has no pass material", 1);
                return false;
            }

            candidate = material.shader;
            if (!candidate || candidate.name != CandidateShaderName)
            {
                var shaderName = candidate ? candidate.name : "none";
                Finish("fail", "flight canopy shader is " + shaderName + ", required " + CandidateShaderName, 1);
                return false;
            }

            baseline = Resources.Load<Shader>(BaselineResource);
            if (!baseline || baseline.name != BaselineShaderName)
            {
                Finish("fail", "baseline shader missing from the player", 1);
                return false;
            }

            if (baseline == candidate)
            {
                Finish("fail", "baseline shader is the candidate shader", 1);
                return false;
            }

            priorScale = Time.timeScale;
            // Near-stop so the flight world holds still while frames still render.
            Time.timeScale = FrozenTimeScale;
            froze = true;
            measureDeadline = Now + MeasureDeadlineSeconds;
            return true;
        }

        private IEnumerator Measure()
        {
            for (var frame = 0; frame < SettleFrames; frame++)
            {
                if (Now > measureDeadline)
                {
                    Finish("fail", "measure deadline during settle", 1);
                    yield break;
                }

                yield return new WaitForEndOfFrame();
                var problem = Guard(CandidateShaderName, true);
                if (problem != null)
                {
                    Finish("fail", problem, 1);
                    yield break;
                }

                Poll(true, null, 0, null);
                if (finished) yield break;
            }

            yield return new WaitForEndOfFrame();
            SealWindow();

            for (var block = 0; block < BlockCount && !finished; block++)
            {
                var candidateFirst = block % 2 == 0;
                var order = candidateFirst ? "AB" : "BA";
                yield return Segment(candidateFirst ? candidate : baseline,
                    candidateFirst ? "candidate" : "baseline", candidateFirst ? CandidateShaderName : BaselineShaderName,
                    block, order);
                if (finished) yield break;
                yield return Segment(candidateFirst ? baseline : candidate,
                    candidateFirst ? "baseline" : "candidate", candidateFirst ? BaselineShaderName : CandidateShaderName,
                    block, order);
            }

            if (finished) yield break;
            var expected = BlockCount * SamplesPerSegment;
            if (Count("candidate") != expected || Count("baseline") != expected)
            {
                Finish("fail", "sample counts are unbalanced", 1);
                yield break;
            }

            foreach (var sample in samples)
            {
                if (sample.GpuMs > 0d && !double.IsNaN(sample.GpuMs) && !double.IsInfinity(sample.GpuMs)) continue;
                Finish("fail", "a recorded sample had no gpu time", 1);
                yield break;
            }

            Finish("pass", "ok", 0);
        }

        private IEnumerator Segment(Shader shader, string arm, string shaderName, int block, string order)
        {
            // The pass fills a property block every draw, so only the shader changes.
            material.shader = shader;
            if (!material.shader || material.shader.name != shaderName)
            {
                Finish("fail", "shader swap failed for " + arm, 1);
                yield break;
            }

            for (var frame = 0; frame < WarmupFrames; frame++)
            {
                if (Now > measureDeadline)
                {
                    Finish("fail", "measure deadline during " + arm + " warmup block " + block, 1);
                    yield break;
                }

                yield return new WaitForEndOfFrame();
                var problem = Guard(shaderName, true);
                if (problem != null)
                {
                    Finish("fail", problem, 1);
                    yield break;
                }

                Poll(true, null, 0, null);
                if (finished) yield break;
            }

            yield return new WaitForEndOfFrame();
            SealWindow();
            if (!sawGpu)
            {
                Finish("fail", missingStamp > 0
                    ? "frame timings had gpu time and no timestamp"
                    : "GPU timings missing or zero after " + arm + " warmup", 1);
                yield break;
            }

            segmentRecorded = 0;
            segmentDiscarded = 0;
            for (var frame = 0; frame < SampleFrameBudget && segmentRecorded < SamplesPerSegment; frame++)
            {
                if (Now > measureDeadline)
                {
                    Finish("fail", "measure deadline during " + arm + " block " + block, 1);
                    yield break;
                }

                yield return new WaitForEndOfFrame();
                var problem = Guard(shaderName, true);
                if (problem != null)
                {
                    Finish("fail", problem, 1);
                    yield break;
                }

                Poll(false, arm, block, order);
                if (finished) yield break;
            }

            if (segmentRecorded < SamplesPerSegment)
            {
                Finish("fail", "arm " + arm + " block " + block + " collected " + segmentRecorded +
                               " gpu timings, required " + SamplesPerSegment, 1);
                yield break;
            }

            yield return new WaitForEndOfFrame();
            SealWindow();
        }

        private void Poll(bool warmup, string arm, int block, string order)
        {
            if (!FrameTimingManager.IsFeatureEnabled())
            {
                Finish("fail", "GPU timing feature unavailable", 1);
                return;
            }

            FrameTimingManager.CaptureFrameTimings();
            var count = FrameTimingManager.GetLatestTimings((uint)timings.Length, timings);
            var fresh = new List<FrameTiming>((int)count);
            var seenThisPoll = new HashSet<ulong>();
            for (var i = 0; i < count; i++)
            {
                var stamp = timings[i].frameStartTimestamp;
                if (stamp == 0)
                {
                    if (GpuReady(timings[i])) missingStamp++;
                    continue;
                }

                if (closed.Contains(stamp) || !seenThisPoll.Add(stamp)) continue;
                if (!GpuReady(timings[i])) continue;
                fresh.Add(timings[i]);
            }

            fresh.Sort((a, b) => a.frameStartTimestamp.CompareTo(b.frameStartTimestamp));
            foreach (var timing in fresh)
            {
                sawGpu = true;
                if (warmup)
                {
                    closed.Add(timing.frameStartTimestamp);
                    continue;
                }

                if (Mathf.Abs(timing.widthScale - 1f) > 0.001f || Mathf.Abs(timing.heightScale - 1f) > 0.001f)
                {
                    Finish("fail", "frame scale " + timing.widthScale.ToString("R", CultureInfo.InvariantCulture) +
                                   "x" + timing.heightScale.ToString("R", CultureInfo.InvariantCulture) + ", required 1", 1);
                    return;
                }

                if (segmentDiscarded < EdgeDiscard)
                {
                    segmentDiscarded++;
                    closed.Add(timing.frameStartTimestamp);
                    continue;
                }

                if (segmentRecorded >= SamplesPerSegment)
                {
                    closed.Add(timing.frameStartTimestamp);
                    continue;
                }

                samples.Add(new Sample
                {
                    Arm = arm,
                    Block = block,
                    Order = order,
                    Index = segmentRecorded,
                    GpuMs = timing.gpuFrameTime,
                    Timestamp = timing.frameStartTimestamp,
                    Complete = timing.cpuTimeFrameComplete,
                    SyncInterval = timing.syncInterval,
                    WidthScale = timing.widthScale,
                    HeightScale = timing.heightScale
                });
                segmentRecorded++;
                closed.Add(timing.frameStartTimestamp);
            }
        }

        private void SealWindow()
        {
            FrameTimingManager.CaptureFrameTimings();
            var count = FrameTimingManager.GetLatestTimings((uint)timings.Length, timings);
            for (var i = 0; i < count; i++)
            {
                var stamp = timings[i].frameStartTimestamp;
                if (stamp != 0) closed.Add(stamp);
            }
        }

        private static bool GpuReady(FrameTiming timing)
        {
            var gpu = timing.gpuFrameTime;
            return gpu > 0d && !double.IsNaN(gpu) && !double.IsInfinity(gpu);
        }

        private string Guard(string expectedShader, bool requireFreeze)
        {
            if (fault != null) return fault;
            var environment = EnvironmentFailure();
            if (environment != null) return environment;
            if (!FrameTimingManager.IsFeatureEnabled()) return "GPU timing feature unavailable";
            if (!host || host.ActiveSector == null) return "no real flight: ActiveSector is null";
            if (!projection || !projection.isActiveAndEnabled) return "flight canopy is not active";
            var live = MaterialOf(projection);
            if (fault != null) return fault;
            if (!live || live != material) return "flight canopy material changed";
            if (!material.shader || material.shader.name != expectedShader)
            {
                var shaderName = material.shader ? material.shader.name : "none";
                return "flight canopy shader is " + shaderName + ", required " + expectedShader;
            }

            var camera = projection.Camera;
            if (!camera || camera.pixelWidth != ScreenWidth || camera.pixelHeight != ScreenHeight)
            {
                var width = camera ? camera.pixelWidth : 0;
                var height = camera ? camera.pixelHeight : 0;
                return "flight frame is " + width + "x" + height + ", required 3840x2160";
            }

            if (!projection.PersonalityEnabled || !projection.Profile || !projection.Profile.personalityEnabled)
                return "canopy personality is off";
            if (!projection.EffectsEnabled) return "canopy effects are off";
            lastState = projection.ActiveState;
            if (projection.ActiveState != CanopyState.Base)
                return "canopy state is " + projection.ActiveState + ", required Base";
            if (projection.Settings.glassDistortion != 0f)
                return "glass distortion is " +
                       projection.Settings.glassDistortion.ToString("R", CultureInfo.InvariantCulture) + ", required 0";
            if (requireFreeze && Mathf.Abs(Time.timeScale - FrozenTimeScale) > 0.0001f)
                return "time scale is " + Time.timeScale.ToString("R", CultureInfo.InvariantCulture) + ", required within 0.0001 of 0.001";
            return null;
        }

        private string EnvironmentFailure()
        {
            if (Application.isBatchMode) return "batch mode has no real flight frame";
            if (Screen.width != ScreenWidth || Screen.height != ScreenHeight)
                return "screen is " + Screen.width + "x" + Screen.height + ", required 3840x2160";
            var quality = QualitySettings.names[QualitySettings.GetQualityLevel()];
            if (quality != QualityName) return "quality is " + quality + ", required " + QualityName;
            if (QualitySettings.vSyncCount != 0)
                return "vsync count is " + QualitySettings.vSyncCount + ", required 0";
            if (Application.targetFrameRate > 0)
                return "frame cap is " + Application.targetFrameRate + ", required off";
            if (OnDemandRendering.renderFrameInterval != 1)
                return "frame interval is " + OnDemandRendering.renderFrameInterval + ", required 1";
            if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Direct3D11)
                return "graphics device is " + SystemInfo.graphicsDeviceType + ", required Direct3D11";
            return null;
        }

        private string LaunchFailure()
        {
            if (fault != null) return fault;
            if (!sawTitle) return "no real flight: title screen did not appear";
            if (!sawHangar) return "no real flight: hangar console did not appear";
            if (!sawSelection) return "no real flight: hangar selection did not initialize";
            if (!launchCalled) return "no real flight: hangar did not launch";
            if (!sawSector) return "no real flight: ActiveSector stayed null";
            if (!sawCanopy) return "no real flight: canopy pass was not active";
            return "no real flight: canopy state stayed " + lastState;
        }

        private HangarSelection SelectionOf(HangarConsole console)
        {
            var value = Field(console, "selection");
            return fault == null ? value as HangarSelection : null;
        }

        private Material MaterialOf(CanopyProjection source)
        {
            var pass = Property(source, "Pass");
            if (fault != null || pass == null) return null;
            var image = Field(pass, "image") as CanopyImage;
            if (fault != null) return null;
            if (image)
            {
                fault = "active canopy pass is an image pass";
                return null;
            }

            return Field(pass, "material") as Material;
        }

        private object Property(object target, string name)
        {
            var property = target.GetType().GetProperty(name,
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (property != null) return property.GetValue(target, null);
            fault = target.GetType().Name + " has no property " + name;
            return null;
        }

        private object Field(object target, string name)
        {
            var field = target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
            if (field != null) return field.GetValue(target);
            fault = target.GetType().Name + " has no field " + name;
            return null;
        }

        private int Count(string arm)
        {
            var count = 0;
            foreach (var sample in samples)
                if (sample.Arm == arm) count++;
            return count;
        }

        private void Finish(string nextStatus, string nextReason, int code)
        {
            if (finished) return;
            finished = true;
            status = nextStatus;
            reason = string.IsNullOrEmpty(nextReason) ? "" : nextReason.Replace('\n', ' ').Replace('\r', ' ');
            StopAllCoroutines();
            try
            {
                WriteLog();
            }
            catch (Exception error)
            {
                Debug.LogError("[CanopyZeroProbe] could not write " + outputPath + ": " + error.Message);
                code = 1;
                status = "fail";
            }

            if (material && candidate) material.shader = candidate;
            if (froze) Time.timeScale = priorScale;

            if (status == "pass") Debug.Log("[CanopyZeroProbe] pass " + outputPath);
            else Debug.LogError("[CanopyZeroProbe] fail " + reason);
            enabled = false;
            Application.Quit(code);
        }

        private void WriteLog()
        {
            var directory = System.IO.Path.GetDirectoryName(outputPath);
            if (!string.IsNullOrEmpty(directory)) System.IO.Directory.CreateDirectory(directory);
            var text = new StringBuilder();
            text.Append("status ").Append(status).Append('\n');
            text.Append("reason ").Append(reason).Append('\n');
            Meta(text, "unity", Application.unityVersion);
            Meta(text, "product", Application.productName);
            Meta(text, "screen", Screen.width + "x" + Screen.height);
            Meta(text, "quality", QualitySettings.names[QualitySettings.GetQualityLevel()]);
            Meta(text, "vSyncCount", QualitySettings.vSyncCount.ToString(CultureInfo.InvariantCulture));
            Meta(text, "targetFrameRate", Application.targetFrameRate.ToString(CultureInfo.InvariantCulture));
            Meta(text, "frameInterval", OnDemandRendering.renderFrameInterval.ToString(CultureInfo.InvariantCulture));
            Meta(text, "graphics", SystemInfo.graphicsDeviceType.ToString());
            Meta(text, "gpu", SystemInfo.graphicsDeviceName);
            Meta(text, "gpuTiming", FrameTimingManager.IsFeatureEnabled() ? "1" : "0");
            Meta(text, "batchMode", Application.isBatchMode ? "1" : "0");
            Meta(text, "armA", "candidate");
            Meta(text, "armB", "baseline");
            Meta(text, "candidateShader", candidate ? candidate.name : CandidateShaderName);
            Meta(text, "baselineShader", baseline ? baseline.name : BaselineShaderName);
            Meta(text, "blocks", BlockPattern());
            Meta(text, "warmupFrames", WarmupFrames.ToString(CultureInfo.InvariantCulture));
            Meta(text, "edgeDiscard", EdgeDiscard.ToString(CultureInfo.InvariantCulture));
            Meta(text, "samplesPerSegment", SamplesPerSegment.ToString(CultureInfo.InvariantCulture));
            Meta(text, "blockCount", BlockCount.ToString(CultureInfo.InvariantCulture));
            Meta(text, "timeScale", Time.timeScale.ToString("R", CultureInfo.InvariantCulture));
            Meta(text, "froze", froze ? "1" : "0");
            Meta(text, "frozenTimeScale", FrozenTimeScale.ToString("R", CultureInfo.InvariantCulture));
            if (projection)
            {
                Meta(text, "state", projection.ActiveState.ToString());
                Meta(text, "personality", projection.PersonalityEnabled ? "1" : "0");
                Meta(text, "profilePersonality",
                    projection.Profile && projection.Profile.personalityEnabled ? "1" : "0");
                Meta(text, "effects", projection.EffectsEnabled ? "1" : "0");
                Meta(text, "glassDistortion",
                    projection.Settings.glassDistortion.ToString("R", CultureInfo.InvariantCulture));
                var camera = projection.Camera;
                Meta(text, "flightFrame", (camera ? camera.pixelWidth : 0) + "x" + (camera ? camera.pixelHeight : 0));
            }

            text.Append("count arm=candidate n=").Append(Count("candidate").ToString(CultureInfo.InvariantCulture)).Append('\n');
            text.Append("count arm=baseline n=").Append(Count("baseline").ToString(CultureInfo.InvariantCulture)).Append('\n');
            foreach (var sample in samples)
            {
                text.Append("sample arm=").Append(sample.Arm)
                    .Append(" block=").Append(sample.Block.ToString(CultureInfo.InvariantCulture))
                    .Append(" order=").Append(sample.Order)
                    .Append(" index=").Append(sample.Index.ToString(CultureInfo.InvariantCulture))
                    .Append(" gpuMs=").Append(sample.GpuMs.ToString("R", CultureInfo.InvariantCulture))
                    .Append(" timestamp=").Append(sample.Timestamp.ToString(CultureInfo.InvariantCulture))
                    .Append(" complete=").Append(sample.Complete.ToString(CultureInfo.InvariantCulture))
                    .Append(" sync=").Append(sample.SyncInterval.ToString(CultureInfo.InvariantCulture))
                    .Append(" widthScale=").Append(sample.WidthScale.ToString("R", CultureInfo.InvariantCulture))
                    .Append(" heightScale=").Append(sample.HeightScale.ToString("R", CultureInfo.InvariantCulture))
                    .Append('\n');
            }

            System.IO.File.WriteAllText(outputPath, text.ToString());
        }

        private static void Meta(StringBuilder text, string key, string value)
        {
            text.Append("meta ").Append(key).Append(' ').Append(value).Append('\n');
        }

        private static string BlockPattern()
        {
            var parts = new string[BlockCount];
            for (var i = 0; i < BlockCount; i++) parts[i] = i % 2 == 0 ? "AB" : "BA";
            return string.Join(",", parts);
        }

        private static double Now => Time.realtimeSinceStartupAsDouble;

        private struct Sample
        {
            public string Arm;
            public int Block;
            public string Order;
            public int Index;
            public double GpuMs;
            public ulong Timestamp;
            public ulong Complete;
            public uint SyncInterval;
            public float WidthScale;
            public float HeightScale;
        }
    }
}
