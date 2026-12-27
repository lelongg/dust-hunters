using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEditor.XR.OpenXR.Features;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;

namespace DustHunters.Editor
{
    public static class ProjectConfigurator
    {
        public const string ApplicationId = "com.lelongg.dusthunters";
        public const string MainScene = "Assets/DustHunters/Scenes/Main.unity";
        const string GeneratedFolder = "Assets/Generated";
        const string PipelinePath = GeneratedFolder + "/UniversalPipeline.asset";
        const string RendererPath = GeneratedFolder + "/UniversalRenderer.asset";
        const string XrSettingsPath = GeneratedFolder + "/XRGeneralSettings.asset";
        const string IconPath = "Assets/DustHunters/Editor/Icon.png";
        const string OpenXrLoader = "UnityEngine.XR.OpenXR.OpenXRLoader";
        const int KeepAllInstancingVariants = 2;

        static readonly string[] EnabledFeatures =
        {
            "com.meta.openxr.feature.metaxr",
            "com.meta.openxr.feature.foveation",
            "com.meta.openxr.feature.subsampledLayout",
            "com.meta.openxr.feature.input.oculustouch.detached",
            "com.meta.openxr.feature.input.metaquestplus.detached",
            "com.unity.openxr.feature.metaquest",
            "com.unity.openxr.feature.input.oculustouch",
            "com.unity.openxr.feature.input.metaquestplus"
        };

        [InitializeOnLoadMethod]
        static void ConfigureNewCheckout()
        {
            if (Application.isBatchMode || File.Exists(PipelinePath)) return;
            EditorApplication.delayCall += Apply;
        }

        [MenuItem("Dust Hunters/Configure project")]
        public static void Apply()
        {
            if (!AssetDatabase.IsValidFolder(GeneratedFolder)) AssetDatabase.CreateFolder("Assets", "Generated");
            ConfigurePlayer();
            ConfigureRendering();
            ConfigureXr();
            ConfigureMeta();
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(MainScene, true) };
            AssetDatabase.SaveAssets();
            Debug.Log("Dust Hunters project configured");
        }

        static void ConfigurePlayer()
        {
            var android = NamedBuildTarget.Android;
            PlayerSettings.companyName = "Dust Hunters";
            PlayerSettings.productName = "Dust Hunters";
            PlayerSettings.SetApplicationIdentifier(android, ApplicationId);
            PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetIl2CppCompilerConfiguration(android, Il2CppCompilerConfiguration.Release);
            PlayerSettings.SetManagedStrippingLevel(android, ManagedStrippingLevel.Low);
            PlayerSettings.SetApiCompatibilityLevel(android, ApiCompatibilityLevel.NET_Standard);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = (AndroidSdkVersions)32;
            PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)34;
            PlayerSettings.Android.preferredInstallLocation = AndroidPreferredInstallLocation.Auto;
            PlayerSettings.Android.forceInternetPermission = false;
            PlayerSettings.Android.forceSDCardPermission = false;
            PlayerSettings.Android.applicationEntry = AndroidApplicationEntry.Activity;
            PlayerSettings.Android.optimizedFramePacing = false;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan });
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            PlayerSettings.graphicsJobs = false;
            PlayerSettings.SetMobileMTRendering(android, true);
            PlayerSettings.gpuSkinning = false;
            PlayerSettings.SplashScreen.show = false;
            PlayerSettings.insecureHttpOption = InsecureHttpOption.NotAllowed;
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(IconPath);
            if (icon) PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
        }

        static void ConfigureRendering()
        {
            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
            if (!renderer)
            {
                renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(renderer, RendererPath);
            }
            renderer.renderingMode = RenderingMode.Forward;
            renderer.intermediateTextureMode = IntermediateTextureMode.Auto;
            EditorUtility.SetDirty(renderer);

            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
            if (!pipeline)
            {
                pipeline = UniversalRenderPipelineAsset.Create(renderer);
                AssetDatabase.CreateAsset(pipeline, PipelinePath);
            }
            pipeline.supportsHDR = false;
            pipeline.msaaSampleCount = 4;
            pipeline.renderScale = 1.1f;
            pipeline.supportsCameraDepthTexture = false;
            pipeline.supportsCameraOpaqueTexture = false;
            pipeline.shadowDistance = 0f;
            EditorUtility.SetDirty(pipeline);

            GraphicsSettings.defaultRenderPipeline = pipeline;
            var current = QualitySettings.GetQualityLevel();
            for (var i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = pipeline;
                QualitySettings.vSyncCount = 0;
                QualitySettings.antiAliasing = 4;
            }
            QualitySettings.SetQualityLevel(current, false);

            var graphics = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset")[0]);
            graphics.FindProperty("m_InstancingStripping").intValue = KeepAllInstancingVariants;
            graphics.ApplyModifiedPropertiesWithoutUndo();
        }

        static void ConfigureXr()
        {
            const BuildTargetGroup group = BuildTargetGroup.Android;
            if (!EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.k_SettingsKey, out XRGeneralSettingsPerBuildTarget settings) || !settings)
            {
                settings = AssetDatabase.LoadAssetAtPath<XRGeneralSettingsPerBuildTarget>(XrSettingsPath);
                if (!settings)
                {
                    settings = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
                    AssetDatabase.CreateAsset(settings, XrSettingsPath);
                }
                EditorBuildSettings.AddConfigObject(XRGeneralSettings.k_SettingsKey, settings, true);
            }
            if (!settings.HasManagerSettingsForBuildTarget(group)) settings.CreateDefaultManagerSettingsForBuildTarget(group);
            var manager = settings.ManagerSettingsForBuildTarget(group);
            if (!manager.activeLoaders.Any(loader => loader is OpenXRLoader) && !XRPackageMetadataStore.AssignLoader(manager, OpenXrLoader, group))
                throw new BuildFailedException("The OpenXR loader could not be enabled for Android");
            EditorUtility.SetDirty(settings);

            FeatureHelpers.RefreshFeatures(group);
            var openXr = OpenXRSettings.GetSettingsForBuildTargetGroup(group);
            if (!openXr) throw new BuildFailedException("OpenXR settings are missing for Android");
            openXr.renderMode = OpenXRSettings.RenderMode.SinglePassInstanced;
            openXr.depthSubmissionMode = OpenXRSettings.DepthSubmissionMode.None;
            var missing = new List<string>();
            foreach (var id in EnabledFeatures)
            {
                var feature = FeatureHelpers.GetFeatureWithIdForBuildTarget(group, id);
                if (!feature)
                {
                    missing.Add(id);
                    continue;
                }
                feature.enabled = true;
                EditorUtility.SetDirty(feature);
            }
            EditorUtility.SetDirty(openXr);
            if (missing.Count > 0) throw new BuildFailedException("Missing OpenXR features: " + string.Join(", ", missing));
        }

        static void ConfigureMeta()
        {
            if (OVRProjectConfig.CachedProjectConfig == null) AssetDatabase.ImportAsset(MainScene, ImportAssetOptions.ForceUpdate);
            var config = OVRProjectConfig.CachedProjectConfig;
            if (config == null) throw new BuildFailedException("The Meta project configuration is not available");
            config.targetDeviceTypes = new List<OVRProjectConfig.DeviceType> { OVRProjectConfig.DeviceType.Quest3, OVRProjectConfig.DeviceType.Quest3S };
            config.handTrackingSupport = OVRProjectConfig.HandTrackingSupport.ControllersAndHands;
            config.anchorSupport = OVRProjectConfig.AnchorSupport.Enabled;
            config.sceneSupport = OVRProjectConfig.FeatureSupport.Required;
            config.insightPassthroughSupport = OVRProjectConfig.FeatureSupport.Required;
            config.isPassthroughCameraAccessEnabled = true;
            config.systemLoadingScreenBackground = OVRProjectConfig.SystemLoadingScreenBackground.ContextualPassthrough;
            config.disableBackups = true;
            config.focusAware = true;
            config.minHorizonOsSdkVersion = 74;
            OVRProjectConfig.CommitProjectConfig(config);
        }
    }
}
