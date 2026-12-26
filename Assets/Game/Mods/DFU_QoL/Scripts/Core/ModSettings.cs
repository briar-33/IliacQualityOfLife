using UnityEngine;
using System;
using DaggerfallWorkshop.Game.Utility.ModSupport;
using DaggerfallWorkshop.Game.Utility.ModSupport.ModSettings;

namespace DFU_QoL
{
    public static class ModSettings
    {
        private static Mod mod;
        public static ModSettingsData settingsData;

        public static bool DebugToolsEnabled { get; private set; }
        public static bool EnhancedRestEnabled { get; private set; } = true;
        public static bool CompassEnemyAlertEnabled { get; private set; } = true;
        public static bool EnhancedInventoryEnabled { get; private set; } = true;
        public static bool EnhancedMapEnabled { get; private set; } = true;
        internal static bool ShowAdditionalMapMarkers { get; set; } = true;
        public static bool EnhancedJournalEnabled { get; private set; } = true;

        public static void Init(Mod modInstance)
        {
            mod = modInstance;

            if (!mod.HasSettings)
            {
                Debug.LogWarning("[DFU_QoL] No settings file found, using defaults");
                EnhancedQuestJournal.QuestTaskDescriptions.Load(mod);
                return;
            }

            try
            {
                settingsData = ModSettingsData.Make(mod);
                LoadSettings();
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("[DFU_QoL] ModSettingsData.Make failed: " + ex.Message);
                settingsData = null;
                LoadSettingsFromJson(mod);
            }

            EnhancedQuestJournal.QuestTaskDescriptions.Load(mod);
        }

        [Serializable]
        sealed class DefaultSettings
        {
            public DefaultSection[] Sections;
        }

        [Serializable]
        sealed class DefaultSection
        {
            public string Name;
            public DefaultToggle[] Keys;
        }

        [Serializable]
        sealed class DefaultToggle
        {
            public string Name;
            public bool Value;
        }

        static void LoadSettingsFromJson(Mod modInstance)
        {
            try
            {
                var asset = modInstance.GetAsset<TextAsset>("modsettings.json");
                if (asset == null)
                    return;

                var defaults = JsonUtility.FromJson<DefaultSettings>(asset.text);
                if (defaults?.Sections == null)
                    return;
                foreach (var section in defaults.Sections)
                {
                    if (section.Keys == null)
                        continue;
                    foreach (var key in section.Keys)
                    {
                        switch (key.Name)
                        {
                            case "EnhancedRestEnabled": EnhancedRestEnabled = key.Value; break;
                            case "CompassEnemyAlertEnabled": CompassEnemyAlertEnabled = key.Value; break;
                            case "EnhancedInventoryEnabled": EnhancedInventoryEnabled = key.Value; break;
                            case "EnhancedMapEnabled": EnhancedMapEnabled = key.Value; break;
                            case "DebugToolsEnabled": DebugToolsEnabled = key.Value; break;
                            case "EnhancedJournalEnabled": EnhancedJournalEnabled = key.Value; break;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[DFU_QoL] Could not read default settings: " + ex.Message);
            }
        }

        public static void LoadSettings()
        {
            if (settingsData == null) return;

            settingsData.LoadLocalValues();

            var enhancements = settingsData.Sections["Enhancements"];
            var debug = settingsData.Sections["Debug"];
            EnhancedJournalEnabled = GetBoolSafe(enhancements, "EnhancedJournalEnabled", true);
            EnhancedMapEnabled = GetBoolSafe(enhancements, "EnhancedMapEnabled", true);
            EnhancedRestEnabled = GetBoolSafe(enhancements, "EnhancedRestEnabled", true);
            CompassEnemyAlertEnabled = GetBoolSafe(enhancements, "CompassEnemyAlertEnabled", true);
            EnhancedInventoryEnabled = GetBoolSafe(enhancements, "EnhancedInventoryEnabled", true);
            DebugToolsEnabled = GetBoolSafe(debug, "DebugToolsEnabled", false);
        }

        static bool GetBoolSafe(Section section, string keyName, bool defaultValue)
        {
            if (section == null)
                return defaultValue;

            foreach (var key in section.Keys)
            {
                if (key.Name == keyName && key.KeyType == KeyType.Toggle)
                {
                    var toggleKey = key as ToggleKey;
                    if (toggleKey != null)
                        return toggleKey.Value;
                }
            }
            return defaultValue;
        }

    }
}
