using System.Reflection;
using HarmonyLib;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CrackRave
{
    /// <summary>
    /// Silences held radios for the duration of the rave and restores them after.
    /// </summary>
    public static class RaveRadio
    {
        internal static bool Suppressed;

        private static readonly FieldInfo SourceField = AccessTools.Field(typeof(Radio), "source");
        private static readonly MethodInfo ApplyMethod = AccessTools.Method(typeof(Radio), "ApplyVolume");

        public static void SetMuted(bool muted)
        {
            Suppressed = muted;
            Radio[] radios = Object.FindObjectsByType<Radio>(
                FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < radios.Length; i++)
            {
                if (radios[i] == null)
                {
                    continue;
                }
                if (ApplyMethod != null)
                {
                    ApplyMethod.Invoke(radios[i], null);
                }
                else if (SourceField?.GetValue(radios[i]) is AudioSource source && muted)
                {
                    source.volume = 0f;
                }
            }
            Debug.Log("[Rave] radios " + (muted ? "muted" : "restored") + " (" + radios.Length + ").");
        }

        [HarmonyPatch(typeof(Radio), "ApplyVolume")]
        internal static class RadioVolumePatch
        {
            [HarmonyPostfix]
            private static void Postfix(Radio __instance)
            {
                if (!Suppressed)
                {
                    return;
                }
                if (SourceField?.GetValue(__instance) is AudioSource source)
                {
                    source.volume = 0f;
                }
            }
        }
    }
}
