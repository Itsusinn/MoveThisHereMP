using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace OniMutiplayerPatch
{
    /// <summary>
    /// The 0.8.1/0.8.2 SetTarget postfix unsubscribes a fresh lambda, leaving
    /// the old target captured. Remove the actual delegates before rebinding.
    /// Let upstream register the new identity, round values and send normally.
    /// </summary>
    internal static class SideScreens
    {
        private static readonly Dictionary<MethodBase, Type> owners = new Dictionary<MethodBase, Type>();
        private static FieldInfo release, edit, toggle;

        internal static void Install(Harmony harmony, Assembly upstream, Type screen)
        {
            var owner = upstream.GetType("ONI_Together.Patches.World.SideScreen." + screen.Name + "_SetTarget_Patch", true);
            var target = screen.GetMethod("SetTarget", new[] { typeof(GameObject) })
                ?? throw new MissingMethodException(screen.Name, "SetTarget(GameObject)");
            if (screen == typeof(SingleCheckboxSideScreen))
                toggle = Callback<Action<bool>>(typeof(KToggle), "onValueChanged");
            else
            {
                release = Callback<System.Action>(typeof(KSlider), "onReleaseHandle");
                edit = Callback<System.Action>(typeof(KInputField), "onEndEdit");
            }

            owners[target] = owner;
            harmony.Patch(target, prefix: new HarmonyMethod(typeof(SideScreens), nameof(BeforeTarget)));
        }

        private static FieldInfo Callback<T>(Type control, string name)
        {
            var field = control.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
            if (field?.FieldType != typeof(T)) throw new MissingFieldException(control.Name, name);
            return field;
        }

        internal static void BeforeTarget(object __instance, MethodBase __originalMethod)
        {
            if (!MP.InSession || !owners.TryGetValue(__originalMethod, out var owner)) return;
            try
            {
                if (__instance is SingleCheckboxSideScreen checkbox)
                {
                    RemovePrevious(checkbox.toggle, toggle, owner);
                    return;
                }

                var sets = __instance is SingleSliderSideScreen single
                    ? single.sliderSets : ((IntSliderSideScreen)__instance).sliderSets;
                if (sets == null) return;
                foreach (var set in sets)
                {
                    if (set == null) continue;
                    RemovePrevious(set.valueSlider, release, owner);
                    RemovePrevious(set.numberInput, edit, owner);
                }
            }
            catch (Exception e)
            {
                owners.Remove(__originalMethod);
                Debug.LogWarning("[OniMutiplayerPatch] disabling cleanup for " + owner.Name + ": " + e);
            }
        }

        private static void RemovePrevious(object control, FieldInfo field, Type owner)
        {
            if (control == null || !(field.GetValue(control) is Delegate callbacks)) return;
            var remaining = callbacks;
            foreach (var callback in callbacks.GetInvocationList())
            {
                // Only the closures nested in this specific upstream patch class.
                if (callback.Method.DeclaringType?.DeclaringType == owner)
                    remaining = Delegate.Remove(remaining, callback);
            }
            if (remaining != callbacks) field.SetValue(control, remaining);
        }
    }
}
