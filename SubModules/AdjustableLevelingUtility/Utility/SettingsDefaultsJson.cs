using AdjustableLeveling.Settings;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using TaleWorlds.Library;

namespace AdjustableLeveling.Utility
{
	internal static class SettingsDefaultsJson
	{
		internal const string DefaultsFileName = "adjustableleveling.defaults.json";

		private static readonly DefaultsModel HardDefaults = new DefaultsModel
		{
			UseFasterLevelingCurve = false,
			MaxCharacterLevel = 62,
			LevelXPModifier = 1f,
			LevelsPerAttributePoint = 4,
			FocusPointsPerLevel = 1,
			MaxAttribute = 10,
			MaxFocusPerSkill = 5,
			AttributePointsAtStart = 15,
			FocusPointsAtStart = 5,
			LearningLimitIncreasePerAttributePoint = 10,
			LearningLimitIncreasePerFocusPoint = 30,
			BaseLearningLimit = 0,
			MinLearningRate = 0f,
			MaxLearningRate = 0f,
			PlayerSkillXPModifier = 1f,
			NPCSkillXPModifier = 1f,
			ClanSkillXPModifier = 1f,
			CompanionSkillXPModifier = 1f,
			TroopXPModifier = 1f,
			EnableLogging = false,
			SmithingResearchModifier = 1f,
			SmithingFreeBuildResearchModifier = 0.1f,
			SkillXPModifiers = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase)
		};

		private class DefaultsModel
		{
			public bool? UseFasterLevelingCurve { get; set; }
			public int? MaxCharacterLevel { get; set; }
			public float? LevelXPModifier { get; set; }
			public int? LevelsPerAttributePoint { get; set; }
			public int? FocusPointsPerLevel { get; set; }
			public int? MaxAttribute { get; set; }
			public int? MaxFocusPerSkill { get; set; }
			public int? AttributePointsAtStart { get; set; }
			public int? FocusPointsAtStart { get; set; }
			public int? LearningLimitIncreasePerAttributePoint { get; set; }
			public int? LearningLimitIncreasePerFocusPoint { get; set; }
			public int? BaseLearningLimit { get; set; }
			public float? MinLearningRate { get; set; }
			public float? MaxLearningRate { get; set; }
			public float? PlayerSkillXPModifier { get; set; }
			public float? NPCSkillXPModifier { get; set; }
			public float? ClanSkillXPModifier { get; set; }
			public float? CompanionSkillXPModifier { get; set; }
			public float? TroopXPModifier { get; set; }
			public bool? EnableLogging { get; set; }
			public float? SmithingResearchModifier { get; set; }
			public float? SmithingFreeBuildResearchModifier { get; set; }
			public Dictionary<string, float> SkillXPModifiers { get; set; }
		}

		internal static bool TryLoad(out string loadedPath, out string error, out Action<MCMSettings> applyAction)
		{
			loadedPath = null;
			error = null;
			applyAction = null;

			try
			{
				var path = ResolveDefaultsPath();
				if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
				{
					error = $"Defaults JSON not found ({DefaultsFileName}).";
					return false;
				}

				var json = File.ReadAllText(path);
				var serializer = new JavaScriptSerializer();

				var defaultsMap = serializer.DeserializeObject(serializer.Serialize(HardDefaults)) as Dictionary<string, object>;
				if (defaultsMap == null)
				{
					error = "Hardcoded defaults are invalid.";
					return false;
				}

				Dictionary<string, object> jsonMap = null;
				try
				{
					jsonMap = serializer.DeserializeObject(json) as Dictionary<string, object>;
				}
				catch
				{
				}

				var changed = false;
				if (jsonMap == null)
				{
					jsonMap = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
					changed = true;
				}

				if (MergeMissingValues(jsonMap, defaultsMap))
					changed = true;

				if (changed)
				{
					var updatedJson = serializer.Serialize(jsonMap);
					File.WriteAllText(path, updatedJson);
				}

				var defaults = serializer.Deserialize<DefaultsModel>(serializer.Serialize(jsonMap));
				if (defaults == null)
				{
					error = "Defaults JSON is empty or invalid.";
					return false;
				}

				applyAction = settings => ApplyDefaults(settings, defaults);
				loadedPath = path;
				return true;
			}
			catch (Exception exc)
			{
				error = $"Failed to load defaults JSON: {exc.Message}";
				return false;
			}
		}

		private static bool MergeMissingValues(IDictionary<string, object> current, IDictionary<string, object> fallback)
		{
			var changed = false;

			foreach (var fallbackEntry in fallback)
			{
				if (!TryGetKeyIgnoreCase(current, fallbackEntry.Key, out var existingKey))
				{
					current[fallbackEntry.Key] = fallbackEntry.Value;
					changed = true;
					continue;
				}

				var currentValue = current[existingKey];
				if (currentValue == null)
				{
					current[existingKey] = fallbackEntry.Value;
					changed = true;
					continue;
				}

				if (currentValue is IDictionary<string, object> currentObject && fallbackEntry.Value is IDictionary<string, object> fallbackObject)
				{
					if (MergeMissingValues(currentObject, fallbackObject))
						changed = true;
				}
			}

			return changed;
		}

		private static bool TryGetKeyIgnoreCase(IDictionary<string, object> source, string key, out string existingKey)
		{
			foreach (var sourceKey in source.Keys)
			{
				if (string.Equals(sourceKey, key, StringComparison.OrdinalIgnoreCase))
				{
					existingKey = sourceKey;
					return true;
				}
			}

			existingKey = null;
			return false;
		}

		private static string ResolveDefaultsPath()
		{
			var candidates = new List<string>();

			try
			{
				var basePath = BasePath.Name;
				if (!string.IsNullOrWhiteSpace(basePath))
					candidates.Add(Path.Combine(basePath, "Modules", "AdjustableLeveling", "ModuleData", DefaultsFileName));
			}
			catch
			{
			}

			try
			{
				var assemblyDir = Path.GetDirectoryName(typeof(SettingsDefaultsJson).Assembly.Location);
				if (!string.IsNullOrWhiteSpace(assemblyDir))
				{
					var moduleRoot = Path.GetFullPath(Path.Combine(assemblyDir, "..", ".."));
					candidates.Add(Path.Combine(moduleRoot, "ModuleData", DefaultsFileName));
				}
			}
			catch
			{
			}

			try
			{
				var cwd = Directory.GetCurrentDirectory();
				if (!string.IsNullOrWhiteSpace(cwd))
					candidates.Add(Path.Combine(cwd, "_Module", "ModuleData", DefaultsFileName));
			}
			catch
			{
			}

			return candidates.FirstOrDefault(File.Exists);
		}

		private static void ApplyDefaults(MCMSettings settings, DefaultsModel defaults)
		{
			if (settings == null || defaults == null)
				return;

			Apply(defaults.UseFasterLevelingCurve, value => settings.UseFasterLevelingCurve = value);
			Apply(defaults.MaxCharacterLevel, value => settings.MaxCharacterLevel = value);
			Apply(defaults.LevelXPModifier, value => settings.LevelXPModifier = value);
			Apply(defaults.LevelsPerAttributePoint, value => settings.LevelsPerAttributePoint = value);
			Apply(defaults.FocusPointsPerLevel, value => settings.FocusPointsPerLevel = value);
			Apply(defaults.MaxAttribute, value => settings.MaxAttribute = value);
			Apply(defaults.MaxFocusPerSkill, value => settings.MaxFocusPerSkill = value);
			Apply(defaults.AttributePointsAtStart, value => settings.AttributePointsAtStart = value);
			Apply(defaults.FocusPointsAtStart, value => settings.FocusPointsAtStart = value);
			Apply(defaults.LearningLimitIncreasePerAttributePoint, value => settings.LearningLimitIncreasePerAttributePoint = value);
			Apply(defaults.LearningLimitIncreasePerFocusPoint, value => settings.LearningLimitIncreasePerFocusPoint = value);
			Apply(defaults.BaseLearningLimit, value => settings.BaseLearningLimit = value);
			Apply(defaults.MinLearningRate, value => settings.MinLearningRate = value);
			Apply(defaults.MaxLearningRate, value => settings.MaxLearningRate = value);
			Apply(defaults.PlayerSkillXPModifier, value => settings.PlayerSkillXPModifier = value);
			Apply(defaults.NPCSkillXPModifier, value => settings.NPCSkillXPModifier = value);
			Apply(defaults.ClanSkillXPModifier, value => settings.ClanSkillXPModifier = value);
			Apply(defaults.CompanionSkillXPModifier, value => settings.CompanionSkillXPModifier = value);
			Apply(defaults.TroopXPModifier, value => settings.TroopXPModifier = value);
			Apply(defaults.EnableLogging, value => settings.EnableLogging = value);
			Apply(defaults.SmithingResearchModifier, value => settings.SmithingResearchModifier = value);
			Apply(defaults.SmithingFreeBuildResearchModifier, value => settings.SmithingFreeBuildResearchModifier = value);

			if (defaults.SkillXPModifiers != null)
			{
				foreach (var kvp in defaults.SkillXPModifiers)
					settings.SkillXPModifiers[kvp.Key] = kvp.Value;
			}
		}

		private static void Apply(float? value, Action<float> setter)
		{
			if (value.HasValue)
				setter(value.Value);
		}

		private static void Apply(int? value, Action<int> setter)
		{
			if (value.HasValue)
				setter(value.Value);
		}

		private static void Apply(bool? value, Action<bool> setter)
		{
			if (value.HasValue)
				setter(value.Value);
		}
	}
}
