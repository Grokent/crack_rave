using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx.Bootstrap;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Networking;

namespace CrackRave
{
    /// <summary>
    /// Registers a "RAVE" station on the boombox radio. The game hardcodes four
    /// stations, so this appends a fifth entry and raises the cycle/clamp limits.
    ///
    /// If khovanet's Custom Radio is installed we stay additive instead of
    /// patching the same methods: its Stations.Build/Count get a postfix so our
    /// station is appended to its list and included in its station count.
    /// </summary>
    internal static class RaveStation
    {
        internal const string StationName = "RAVE";

        internal static readonly RadioStation Slot = new RadioStation
        {
            nameKey = StationName,
            volume = 1f,
        };

        private static readonly List<AudioClip> Clips = new List<AudioClip>();
        private static double[] _starts;
        private static double _total;
        private static bool _ready;

        private static readonly AccessTools.FieldRef<Radio, RadioStation[]> StationsField =
            AccessTools.FieldRefAccess<Radio, RadioStation[]>("stations");

        internal static bool CustomRadioPresent =>
            Chainloader.PluginInfos != null && Chainloader.PluginInfos.ContainsKey("crackmods.radio");

        internal static void Initialize(Harmony harmony)
        {
            try
            {
                Install(harmony);
            }
            catch (Exception exception)
            {
                RavePlugin.Log?.LogError("[Rave] radio station setup failed: " + exception);
            }
        }

        private static void Install(Harmony harmony)
        {
            harmony.Patch(
                AccessTools.Method(typeof(Radio), "StationPlayhead"),
                prefix: new HarmonyMethod(typeof(RaveStation), nameof(PlayheadPrefix)));
            harmony.Patch(
                AccessTools.Method(typeof(Radio), "AnimateButtons"),
                prefix: new HarmonyMethod(typeof(RaveStation), nameof(AnimateButtonsPrefix)));
            harmony.Patch(
                AccessTools.Method(typeof(Radio), "Update"),
                postfix: new HarmonyMethod(typeof(RaveStation), nameof(UpdatePostfix)));

            if (CustomRadioPresent)
            {
                PatchCustomRadio(harmony);
            }
            else
            {
                harmony.Patch(
                    AccessTools.Method(typeof(Radio), "Awake"),
                    postfix: new HarmonyMethod(typeof(RaveStation), nameof(AwakePostfix)));
                harmony.Patch(
                    AccessTools.Method(typeof(Radio), "OnUseStart"),
                    transpiler: new HarmonyMethod(typeof(RaveStation), nameof(StationCountTranspiler)));
                harmony.Patch(
                    AccessTools.Method(typeof(Radio), "UserCode_CmdSetStation__Int32"),
                    transpiler: new HarmonyMethod(typeof(RaveStation), nameof(StationCountTranspiler)));
                harmony.Patch(
                    AccessTools.Method(typeof(Radio), "ApplyState"),
                    transpiler: new HarmonyMethod(typeof(RaveStation), nameof(StationClampTranspiler)));
                harmony.Patch(
                    AccessTools.Method(typeof(Radio), "ApplyItemSaveData"),
                    transpiler: new HarmonyMethod(typeof(RaveStation), nameof(StationClampTranspiler)));
            }

            GameObject go = new GameObject("RaveStationLoader");
            go.hideFlags = HideFlags.HideAndDontSave;
            UnityEngine.Object.DontDestroyOnLoad(go);
            go.AddComponent<Loader>();

            RavePlugin.Log?.LogInfo("[Rave] radio station hook installed (" +
                (CustomRadioPresent ? "Custom Radio compatibility mode" : "standalone") + ").");
        }

        private static void PatchCustomRadio(Harmony harmony)
        {
            Type stations = AccessTools.TypeByName("CustomRadio.Stations");
            if (stations == null)
            {
                RavePlugin.Log?.LogWarning("[Rave] Custom Radio found but Stations type was not; station disabled.");
                return;
            }
            MethodInfo build = AccessTools.Method(stations, "Build");
            MethodInfo count = AccessTools.PropertyGetter(stations, "Count");
            if (build == null || count == null)
            {
                RavePlugin.Log?.LogWarning("[Rave] Custom Radio internals changed; station disabled.");
                return;
            }
            harmony.Patch(build, postfix: new HarmonyMethod(typeof(RaveStation), nameof(CustomBuildPostfix)));
            harmony.Patch(count, postfix: new HarmonyMethod(typeof(RaveStation), nameof(CustomCountPostfix)));
        }

        private static void CustomBuildPostfix(ref RadioStation[] __result)
        {
            if (__result == null)
            {
                return;
            }
            if (__result.Length > 0 && ReferenceEquals(__result[__result.Length - 1], Slot))
            {
                return;
            }
            RadioStation[] grown = new RadioStation[__result.Length + 1];
            Array.Copy(__result, grown, __result.Length);
            grown[grown.Length - 1] = Slot;
            __result = grown;
        }

        private static void CustomCountPostfix(ref int __result)
        {
            __result += 1;
        }

        private static void AwakePostfix(Radio __instance)
        {
            RadioStation[] stations = StationsField.Invoke(__instance);
            if (stations == null)
            {
                return;
            }
            if (stations.Length > 0 && ReferenceEquals(stations[stations.Length - 1], Slot))
            {
                return;
            }
            RadioStation[] grown = new RadioStation[stations.Length + 1];
            Array.Copy(stations, grown, stations.Length);
            grown[grown.Length - 1] = Slot;
            StationsField.Invoke(__instance) = grown;
        }

        private static void AnimateButtonsPrefix(ref int index)
        {
            index %= Radio.StationCount;
        }

        private static bool PlayheadPrefix(Radio __instance, int index, ref double __result)
        {
            RadioStation[] stations = StationsField.Invoke(__instance);
            if (stations == null || index < 0 || index >= stations.Length || !ReferenceEquals(stations[index], Slot))
            {
                return true;
            }
            if (!_ready)
            {
                return true;
            }
            double offset;
            AudioClip clip = ClipAt(GameTime.Now, out offset);
            if (clip == null)
            {
                return true;
            }
            if (stations[index].clip != clip)
            {
                stations[index].clip = clip;
            }
            __result = offset;
            return false;
        }

        private static void UpdatePostfix(Radio __instance)
        {
            if (!_ready)
            {
                return;
            }
            RadioStation[] stations = StationsField.Invoke(__instance);
            if (stations == null || stations.Length == 0 ||
                !ReferenceEquals(stations[stations.Length - 1], Slot))
            {
                return;
            }
            double offset;
            AudioClip clip = ClipAt(GameTime.Now, out offset);
            if (clip != null && stations[stations.Length - 1].clip != clip)
            {
                stations[stations.Length - 1].clip = clip;
            }
        }

        private static IEnumerable<CodeInstruction> StationCountTranspiler(IEnumerable<CodeInstruction> instructions)
        {
            foreach (CodeInstruction instruction in instructions)
            {
                if (instruction.opcode == OpCodes.Ldc_I4_4)
                {
                    yield return new CodeInstruction(OpCodes.Ldc_I4, 5).MoveLabelsFrom(instruction);
                }
                else
                {
                    yield return instruction;
                }
            }
        }

        private static IEnumerable<CodeInstruction> StationClampTranspiler(IEnumerable<CodeInstruction> instructions)
        {
            foreach (CodeInstruction instruction in instructions)
            {
                if (instruction.opcode == OpCodes.Ldc_I4_3)
                {
                    yield return new CodeInstruction(OpCodes.Ldc_I4, 4).MoveLabelsFrom(instruction);
                }
                else
                {
                    yield return instruction;
                }
            }
        }

        private static AudioClip ClipAt(double now, out double offset)
        {
            offset = 0.0;
            if (!_ready || Clips.Count == 0 || _total <= 0.0)
            {
                return null;
            }
            double t = now % _total;
            if (t < 0.0)
            {
                t += _total;
            }
            int index = _starts.Length - 1;
            for (int i = 0; i < _starts.Length; i++)
            {
                if (t < _starts[i])
                {
                    index = Mathf.Max(0, i - 1);
                    break;
                }
            }
            offset = t - _starts[index];
            return Clips[index];
        }

        private sealed class Loader : MonoBehaviour
        {
            private IEnumerator Start()
            {
                for (int i = 0; i < RavePlugin.TrackFiles.Length; i++)
                {
                    string file = Path.Combine(RavePlugin.PluginDirectory, "audio", RavePlugin.TrackFiles[i]);
                    if (!File.Exists(file))
                    {
                        RavePlugin.Log?.LogWarning("[Rave] station track missing: " + file);
                        continue;
                    }
                    AudioClip clip = null;
                    string uri = new Uri(Path.GetFullPath(file)).AbsoluteUri;
                    using (UnityWebRequest request =
                        UnityWebRequestMultimedia.GetAudioClip(uri, AudioType.OGGVORBIS))
                    {
                        DownloadHandlerAudioClip handler = (DownloadHandlerAudioClip)request.downloadHandler;
                        handler.compressed = true;
                        yield return request.SendWebRequest();
                        if (request.result == UnityWebRequest.Result.Success)
                        {
                            clip = handler.audioClip;
                        }
                        else
                        {
                            RavePlugin.Log?.LogWarning("[Rave] station track failed: " + file + " (" + request.error + ")");
                        }
                    }
                    if (clip != null && clip.length > 0f)
                    {
                        Clips.Add(clip);
                    }
                }

                _starts = new double[Clips.Count];
                _total = 0.0;
                for (int i = 0; i < Clips.Count; i++)
                {
                    _starts[i] = _total;
                    _total += Clips[i].length;
                }
                _ready = Clips.Count > 0;
                if (_ready)
                {
                    Slot.clip = Clips[0];
                    RavePlugin.Log?.LogInfo("[Rave] station ready: " + Clips.Count + " track(s), " +
                        (_total / 60.0).ToString("0.0") + " min.");
                }
            }
        }
    }
}
