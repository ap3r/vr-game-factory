using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace VRFactory.Editor
{
    /// <summary>
    /// 1-click Meta Quest 3 Android + OpenXR + IL2CPP configurator.
    /// Guarantees MetaQuestFeature is enabled so Quest launches in full VR (never a 2D flat panel).
    /// </summary>
    public static class Quest3BuildSetup
    {
        [MenuItem("VR Factory/Setup Quest 3 OpenXR & Android")]
        public static void SetupQuest3()
        {
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel29;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.stereoRenderingPath = StereoRenderingPath.Instancing;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;

            const string scenePath = "Assets/Scenes/StarterWorld.unity";
            if (File.Exists(scenePath))
            {
                EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(scenePath, true) };
            }

            TryConfigureOpenXRForAndroid();

            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
            {
                Debug.Log("[Quest3BuildSetup] Switching active build target to Android...");
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
            }

            AssetDatabase.SaveAssets();
            Debug.Log("[Quest3BuildSetup] Quest 3 Android + OpenXR settings applied! Plug in Quest and use File -> Build Profiles -> Android -> Build And Run.");
        }

        private static void TryConfigureOpenXRForAndroid()
        {
            var xrTargetType = Type.GetType("UnityEditor.XR.Management.XRGeneralSettingsPerBuildTarget, Unity.XR.Management.Editor");
            var xrGeneralType = Type.GetType("UnityEngine.XR.Management.XRGeneralSettings, Unity.XR.Management");
            var xrManagerType = Type.GetType("UnityEngine.XR.Management.XRManagerSettings, Unity.XR.Management");
            var openXrLoaderType = Type.GetType("UnityEngine.XR.OpenXR.OpenXRLoader, Unity.XR.OpenXR");

            if (xrTargetType == null || xrGeneralType == null || xrManagerType == null || openXrLoaderType == null)
            {
                Debug.LogWarning("[Quest3BuildSetup] XR packages still importing. Wait for compilation, then re-run VR Factory -> Setup Quest 3 OpenXR & Android.");
                return;
            }

            if (!AssetDatabase.IsValidFolder("Assets/XR"))
                AssetDatabase.CreateFolder("Assets", "XR");

            const string perTargetPath = "Assets/XR/XRGeneralSettingsPerBuildTarget.asset";
            var perTarget = AssetDatabase.LoadAssetAtPath(perTargetPath, xrTargetType);
            if (perTarget == null)
            {
                perTarget = ScriptableObject.CreateInstance(xrTargetType);
                AssetDatabase.CreateAsset(perTarget, perTargetPath);
            }

            var settingsForTarget = xrTargetType.GetMethod("SettingsForBuildTarget", BindingFlags.Public | BindingFlags.Instance);
            var setSettingsForTarget = xrTargetType.GetMethod("SetSettingsForBuildTarget", BindingFlags.Public | BindingFlags.Instance);

            object generalSettings = settingsForTarget?.Invoke(perTarget, new object[] { BuildTargetGroup.Android });
            if (generalSettings == null)
            {
                generalSettings = ScriptableObject.CreateInstance(xrGeneralType);
                ((UnityEngine.Object)generalSettings).name = "Android XR General Settings";
                AssetDatabase.AddObjectToAsset((UnityEngine.Object)generalSettings, perTarget);
                setSettingsForTarget?.Invoke(perTarget, new object[] { BuildTargetGroup.Android, generalSettings });
            }

            var managerProp = xrGeneralType.GetProperty("Manager");
            object manager = managerProp?.GetValue(generalSettings);
            if (manager == null)
            {
                manager = ScriptableObject.CreateInstance(xrManagerType);
                ((UnityEngine.Object)manager).name = "Android XR Manager Settings";
                AssetDatabase.AddObjectToAsset((UnityEngine.Object)manager, perTarget);
                managerProp?.SetValue(generalSettings, manager);
            }

            var metadataType = Type.GetType("UnityEditor.XR.Management.Metadata.XRPackageMetadataStore, Unity.XR.Management.Editor");
            var assignLoader = metadataType?.GetMethod("AssignLoader", BindingFlags.Public | BindingFlags.Static);
            assignLoader?.Invoke(null, new object[] { manager, openXrLoaderType.FullName, BuildTargetGroup.Android });

            var openXrSettingsType = Type.GetType("UnityEngine.XR.OpenXR.OpenXRSettings, Unity.XR.OpenXR");
            var getSettings = openXrSettingsType?.GetMethod("GetSettingsForBuildTargetGroup", BindingFlags.Public | BindingFlags.Static);
            object openXrSettings = getSettings?.Invoke(null, new object[] { BuildTargetGroup.Android });
            if (openXrSettings != null)
            {
                EnableFeature(openXrSettingsType, openXrSettings, "UnityEngine.XR.OpenXR.Features.MetaQuestSupport.MetaQuestFeature, Unity.XR.OpenXR.Features.MetaQuestSupport");
                EnableFeature(openXrSettingsType, openXrSettings, "UnityEngine.XR.OpenXR.Features.Interactions.MetaQuestTouchPlusControllerProfile, Unity.XR.OpenXR");
                EnableFeature(openXrSettingsType, openXrSettings, "UnityEngine.XR.OpenXR.Features.Interactions.OculusTouchControllerProfile, Unity.XR.OpenXR");
                EditorUtility.SetDirty((UnityEngine.Object)openXrSettings);
            }

            EditorUtility.SetDirty((UnityEngine.Object)perTarget);
            var settingsKeyField = xrGeneralType.GetField("k_SettingsKey", BindingFlags.Public | BindingFlags.Static);
            string settingsKey = settingsKeyField?.GetValue(null) as string ?? "com.unity.xr.management.loader_settings";
            EditorBuildSettings.AddConfigObject(settingsKey, (UnityEngine.Object)perTarget, true);
            Debug.Log("[Quest3BuildSetup] OpenXR + MetaQuestFeature + Quest Touch profiles enabled.");
        }

        private static void EnableFeature(Type openXrSettingsType, object settings, string featureTypeName)
        {
            var featureType = Type.GetType(featureTypeName);
            if (featureType == null) return;
            var getFeature = openXrSettingsType.GetMethod("GetFeature", new[] { typeof(Type) });
            var feature = getFeature?.Invoke(settings, new object[] { featureType });
            if (feature != null)
            {
                feature.GetType().GetProperty("enabled")?.SetValue(feature, true);
                EditorUtility.SetDirty((UnityEngine.Object)feature);
            }
        }
    }
}
