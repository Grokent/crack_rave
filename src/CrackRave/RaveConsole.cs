using System;
using System.Reflection;
using HarmonyLib;

namespace CrackRave
{
    [HarmonyPatch(typeof(ConsoleApp), "ServerRun")]
    internal static class ConsoleDanceBreakPatch
    {
        private static readonly MethodInfo Literal =
            AccessTools.Method(typeof(ConsoleApp), "Literal", new[] { typeof(string) });

        [HarmonyPrefix]
        private static bool Prefix(ConsoleApp __instance, string command)
        {
            if (command == null ||
                !command.Trim().Equals("DANCEBREAK", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            Literal?.Invoke(__instance, new object[] { "FACS> " + command });
            Literal?.Invoke(__instance, new object[] { "DANCE BREAK AUTHORIZED. Lights down, glowsticks out." });
            RavePlugin.TriggerFromConsole();
            return false;
        }
    }

    [HarmonyPatch(typeof(ConsoleApp), "ServerHelp")]
    internal static class ConsoleDanceBreakHelpPatch
    {
        private static readonly MethodInfo HelpItem =
            AccessTools.Method(typeof(ConsoleApp), "HelpItem", new[] { typeof(string), typeof(string) });

        [HarmonyPostfix]
        private static void Postfix(ConsoleApp __instance)
        {
            HelpItem?.Invoke(__instance, new object[] { "DANCEBREAK", "Start a dance break." });
        }
    }
}
