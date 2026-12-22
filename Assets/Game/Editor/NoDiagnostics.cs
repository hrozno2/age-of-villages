using System;
using System.Reflection;
using UnityEngine;

namespace AgeOfVillages.EditorTools
{
    /// <summary>
    /// The built game must not report to Unity (engine-data.unity3d.com): the owner asked. Unity 6.7 keeps the switch
    /// ("Diagnostic Data collection", Project Settings > Services > Diagnostics and each build profile) on an internal type,
    /// UnityEditor.EngineDiagnostics.EngineDiagnosticsSettings, so it is set off by name before every build. The log line says
    /// what it found, so a Unity update that renames it shows in the build log.
    /// </summary>
    public static class NoDiagnostics
    {
        const BindingFlags Any = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        public static void Off()
        {
            var t = typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.EngineDiagnostics.EngineDiagnosticsSettings");
            if (t == null) { Debug.LogWarning("[NoDiagnostics] EngineDiagnosticsSettings not found"); return; }
            var isOn = t.GetMethod("IsEnabled", Any, null, Type.EmptyTypes, null);
            object before = isOn?.Invoke(null, null);
            t.GetProperty("enabled", Any)?.SetValue(null, false);
            var state = t.Assembly.GetType("UnityEditor.EngineDiagnostics.BuildProfileEngineDiagnosticsState");
            var setProfile = t.GetMethod("SetActiveBuildProfileState", Any);
            if (state != null && setProfile != null) setProfile.Invoke(null, new[] { Enum.Parse(state, "Disabled") });
            object module = t.GetMethod("GetInsightsModuleEnabled", Any)?.Invoke(null, null);
            Debug.Log("[NoDiagnostics] engine diagnostics was " + before + ", now " + isOn?.Invoke(null, null) + "; module " + module);
            UnityEditor.AssetDatabase.SaveAssets();
        }
    }
}
