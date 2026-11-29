using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace CrackRave
{
    /// <summary>
    /// The rave as a proper WorldEvent, so it takes part in the random event bag
    /// alongside the pizza party, hazards, etc.
    /// </summary>
    public sealed class RaveEvent : WorldEvent
    {
        protected override void OnServerBegin()
        {
            Debug.Log("[Rave] RaveEvent began from the event rotation.");
            RavePlugin.TriggerFromEvent();
        }

        protected override void OnServerEnd()
        {
            Debug.Log("[Rave] RaveEvent ended.");
            RavePlugin.EndFromEvent();
        }

        public override bool ServerCanRun()
        {
            return !RavePlugin.IsRaving;
        }

        public override void ServerTick()
        {
            // The rave timer (or F9/console) can end it before the event director
            // would otherwise clear the slot.
            if (!RavePlugin.IsRaving)
            {
                ServerRequestEnd();
            }
        }
    }

    [HarmonyPatch(typeof(EventDirector), "Awake")]
    internal static class RaveEventRegistration
    {
        internal static RaveEvent Instance;

        [HarmonyPostfix]
        private static void Postfix(EventDirector __instance)
        {
            if (__instance == null || EventDirector.instance != __instance)
            {
                return;
            }
            FieldInfo field = AccessTools.Field(typeof(EventDirector), "events");
            WorldEvent[] events = field?.GetValue(__instance) as WorldEvent[];
            if (events == null)
            {
                return;
            }
            for (int i = 0; i < events.Length; i++)
            {
                if (events[i] is RaveEvent)
                {
                    return;
                }
            }
            if (events.Length >= 32)
            {
                Debug.LogWarning("[Rave] event list is full; rave not added to the rotation.");
                return;
            }

            GameObject host = new GameObject("Rave Event");
            host.transform.SetParent(__instance.transform, false);
            RaveEvent evt = host.AddComponent<RaveEvent>();

            Set(evt, "idOverride", "Rave");
            Set(evt, "schedulable", true);
            Set(evt, "weight", 1f);
            Set(evt, "minDay", 4);
            Set(evt, "cooldownDays", 3);
            Set(evt, "earliestHour", 10);
            Set(evt, "latestHour", 18);
            Set(evt, "requiresWorkPhase", true);
            Set(evt, "minPlayers", 1);
            Set(evt, "canOverlap", true);
            Set(evt, "canBeOverlapped", true);
            Set(evt, "dayEvent", false);

            Array.Resize(ref events, events.Length + 1);
            events[events.Length - 1] = evt;
            field.SetValue(__instance, events);
            Instance = evt;
            Debug.Log("[Rave] registered in the random event rotation (#" + (events.Length - 1) + ").");
        }

        private static void Set(WorldEvent evt, string name, object value)
        {
            AccessTools.Field(typeof(WorldEvent), name)?.SetValue(evt, value);
        }
    }
}
