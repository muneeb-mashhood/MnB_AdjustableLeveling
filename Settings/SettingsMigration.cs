using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;

namespace AdjustableLeveling.Settings
{
	/// <summary>
	/// Carries the settings of Adjustable Leveling 1.x and 2.0 over to this version. Each version keeps its
	/// settings in a file of its own, next to the others, so on first start the old file is read, its values are
	/// converted to what they mean now, and the result is written as this version's file. The old file is left
	/// as it is, and a folder that already has a file of this version is never touched.
	/// Uses nothing of the game, so it can run before the settings are registered.
	/// </summary>
	public static class SettingsMigration
	{
		public const string FileV1 = "AdjustableLeveling.json";
		public const string FileV2 = "AdjustableLeveling_v2.json";
		public const string FileV3 = "AdjustableLeveling_v3.json";
		private const string FolderName = "AdjustableLeveling";

		private static readonly Regex PerSkillKey = new Regex("^(Player|NPC|Clan|Companion)SkillXPModifier_.+$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

		// Settings that mean the same in every version.
		private static readonly string[] SameInAllVersions =
		{
			"LevelXPModifier", "BaseLearningLimit", "MinLearningRate", "MaxLearningRate",
			"PlayerSkillXPModifier", "NPCSkillXPModifier", "ClanSkillXPModifier", "CompanionSkillXPModifier",
			"TroopXPModifier", "SmithingResearchModifier"
		};

		// Plain numbers: 1.x and this version apply them as set, 2.0 used 0 for "the game's value".
		private static readonly string[] PlainNumbers =
		{
			GameValues.MaxCharacterLevel, GameValues.LevelsPerAttributePoint, GameValues.FocusPointsPerLevel,
			GameValues.MaxAttribute, GameValues.MaxFocusPerSkill, GameValues.AttributePointsAtStart, GameValues.FocusPointsAtStart
		};

		// The values 2.0 started with; a 2.0 file that still holds exactly these was never changed by the player.
		private static readonly Dictionary<string, double> DefaultsV2 = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase)
		{
			{ "SmithingResearchModifier", 1 }, { "SmithingFreeBuildResearchModifier", 1 }, { "TroopXPModifier", 1 },
			{ "LearningLimitAttributeMultiplier", 1 }, { "LearningLimitFocusMultiplier", 1 }, { "BaseLearningLimit", 0 },
			{ "UseSmoothLearningRate", 0 }, { "MinLearningRate", 0 }, { "MaxLearningRate", 0 },
			{ "PlayerSkillXPModifier", 1 }, { "NPCSkillXPModifier", 1 }, { "ClanSkillXPModifier", 1 }, { "CompanionSkillXPModifier", 1 },
			{ "MaxCharacterLevel", 0 }, { "LevelXPModifier", 1 }, { "UseCustomLevelCurve", 0 }, { "CustomCurveBase", 25 }, { "CustomCurveExponent", 3 },
			{ "LevelsPerAttributePoint", 0 }, { "FocusPointsPerLevel", 0 }, { "MaxAttribute", 0 }, { "MaxFocusPerSkill", 0 },
			{ "AttributePointsAtStart", 0 }, { "FocusPointsAtStart", 0 }
		};

		/// <summary>
		/// Looks through the main-menu settings folder and every campaign's settings folder below
		/// <paramref name="modSettingsRoot"/>. Returns one line per folder that was carried over or failed.
		/// </summary>
		public static List<string> Run(string modSettingsRoot)
		{
			var report = new List<string>();
			try
			{
				if (string.IsNullOrWhiteSpace(modSettingsRoot) || !Directory.Exists(modSettingsRoot))
					return report;

				var folders = new List<string>
				{
					Path.Combine(modSettingsRoot, FolderName),
					Path.Combine(modSettingsRoot, "Global", FolderName)
				};
				var perCampaign = Path.Combine(modSettingsRoot, "PerCampaign");
				if (Directory.Exists(perCampaign))
				{
					foreach (var campaign in Directory.GetDirectories(perCampaign))
						folders.Add(Path.Combine(campaign, FolderName));
				}

				foreach (var folder in folders)
				{
					try
					{
						var line = MigrateFolder(folder);
						if (line != null)
							report.Add(line);
					}
					catch (Exception exc)
					{
						report.Add($"failed for '{folder}': {exc.GetType().Name}: {exc.Message}");
					}
				}
			}
			catch (Exception exc)
			{
				report.Add($"failed: {exc.GetType().Name}: {exc.Message}");
			}
			return report;
		}

		/// <summary>True when a line of <see cref="Run"/> reports settings that were carried over.</summary>
		public static bool IsCarriedOver(string reportLine) => reportLine != null && reportLine.StartsWith("carried over", StringComparison.Ordinal);

		private static string MigrateFolder(string folder)
		{
			if (!Directory.Exists(folder))
				return null;

			var target = Path.Combine(folder, FileV3);
			if (File.Exists(target))
				return null;

			var v1 = ReadFile(Path.Combine(folder, FileV1));
			var v2 = ReadFile(Path.Combine(folder, FileV2));

			// 2.0 is the newer of the two, so its file wins, unless the player never changed anything in it:
			// then the 1.x file still describes how their game played.
			JObject converted;
			string from;
			if (v2 != null && !IsUnchangedV2(v2))
			{
				converted = FromV2(v2);
				from = "2.0";
			}
			else if (v1 != null)
			{
				converted = FromV1(v1);
				from = "1.x";
			}
			else
			{
				return null;
			}

			File.WriteAllText(target, converted.ToString(Newtonsoft.Json.Formatting.Indented));
			return $"carried over from {from}: '{target}'";
		}

		private static JObject ReadFile(string path)
		{
			try
			{
				return File.Exists(path) ? JObject.Parse(File.ReadAllText(path)) : null;
			}
			catch
			{
				return null;
			}
		}

		/// <summary>
		/// 1.x: the level curve, the smooth learning rate and the learning limit numbers were always in effect;
		/// in this version they are settings, so they are switched on with the values 1.x used.
		/// </summary>
		public static JObject FromV1(JObject old)
		{
			var result = new JObject();
			CopySame(old, result);
			CopyPerSkill(old, result);

			foreach (var key in PlainNumbers)
			{
				if (TryNumber(old, key, out var value) && value >= 1)
					result[key] = ClampInt(value, 1, key == GameValues.MaxCharacterLevel ? 1024 : 1000);
			}

			// 1.x defaults for the learning limits were the game's numbers; a missing value keeps this version's default.
			if (TryNumber(old, "LearningLimitIncreasePerAttributePoint", out var perAttribute))
				result["LearningLimitIncreasePerAttributePoint"] = ClampInt(perAttribute, 0, 1000);
			if (TryNumber(old, "LearningLimitIncreasePerFocusPoint", out var perFocus))
				result["LearningLimitIncreasePerFocusPoint"] = ClampInt(perFocus, 0, 1000);

			// 1.x always used its own learning rate.
			result["UseSmoothLearningRate"] = true;

			// 1.x always used its own level curve: 500 x Level ^ 2 when "faster" was on, else 25 x Level ^ 3.
			var faster = TryNumber(old, "UseFasterLevelingCurve", out var fasterValue) && fasterValue != 0;
			result["UseFasterLevelingCurve"] = faster;
			result["UseCustomLevelCurve"] = !faster;
			result["CustomCurveBase"] = 25;
			result["CustomCurveExponent"] = 3.0;

			// 1.x replaced the game's free build factor (0.1) with this setting; now it multiplies the game's result.
			if (TryNumber(old, "SmithingFreeBuildResearchModifier", out var freeBuild))
				result["SmithingFreeBuildResearchModifier"] = Math.Round(Clamp(freeBuild / 0.1, 0, 100), 2);

			return result;
		}

		/// <summary>
		/// 2.0: plain numbers used 0 for "the game's value", and the learning limit settings were multipliers
		/// of the game's 10 per attribute point and 30 per focus point.
		/// </summary>
		public static JObject FromV2(JObject old)
		{
			var result = new JObject();
			CopySame(old, result);
			CopyPerSkill(old, result);

			foreach (var key in PlainNumbers)
			{
				// 0 meant the game's value, which is this version's default: leave it out.
				if (TryNumber(old, key, out var value) && value >= 1)
					result[key] = ClampInt(value, 1, key == GameValues.MaxCharacterLevel ? 1024 : 1000);
			}

			if (TryNumber(old, "LearningLimitAttributeMultiplier", out var attributeMultiplier))
				result["LearningLimitIncreasePerAttributePoint"] = ClampInt(attributeMultiplier * GameValues.LearningLimitPerAttributePoint, 0, 1000);
			if (TryNumber(old, "LearningLimitFocusMultiplier", out var focusMultiplier))
				result["LearningLimitIncreasePerFocusPoint"] = ClampInt(focusMultiplier * GameValues.LearningLimitPerFocusPoint, 0, 1000);

			if (TryNumber(old, "UseSmoothLearningRate", out var smooth))
				result["UseSmoothLearningRate"] = smooth != 0;
			if (TryNumber(old, "UseCustomLevelCurve", out var custom))
				result["UseCustomLevelCurve"] = custom != 0;
			if (TryNumber(old, "CustomCurveBase", out var curveBase))
				result["CustomCurveBase"] = ClampInt(curveBase, 1, 100000);
			if (TryNumber(old, "CustomCurveExponent", out var exponent))
				result["CustomCurveExponent"] = Clamp(exponent, 0, 6);
			if (TryNumber(old, "SmithingFreeBuildResearchModifier", out var freeBuild))
				result["SmithingFreeBuildResearchModifier"] = Clamp(freeBuild, 0, 100);

			return result;
		}

		/// <summary>True when no value of a 2.0 file differs from what 2.0 started with.</summary>
		public static bool IsUnchangedV2(JObject file)
		{
			foreach (var property in file.Properties())
			{
				if (!TryNumber(file, property.Name, out var value))
					continue;
				if (PerSkillKey.IsMatch(property.Name))
				{
					if (Math.Abs(value - 1d) > 0.0001)
						return false;
				}
				else if (DefaultsV2.TryGetValue(property.Name, out var standard) && Math.Abs(value - standard) > 0.0001)
				{
					return false;
				}
			}
			return true;
		}

		private static void CopySame(JObject old, JObject result)
		{
			foreach (var key in SameInAllVersions)
			{
				if (!TryNumber(old, key, out var value))
					continue;
				if (key == "BaseLearningLimit")
					result[key] = ClampInt(value, 0, 1000);
				else
					result[key] = Clamp(value, 0, 100);
			}
		}

		private static void CopyPerSkill(JObject old, JObject result)
		{
			foreach (var property in old.Properties())
			{
				if (PerSkillKey.IsMatch(property.Name) && TryNumber(old, property.Name, out var value))
					result[property.Name] = Clamp(value, 0, 100);
			}
		}

		/// <summary>A number or a true/false value (1 or 0) of the file; false when it is missing or something else.</summary>
		private static bool TryNumber(JObject file, string key, out double value)
		{
			value = 0d;
			var token = file.GetValue(key, StringComparison.OrdinalIgnoreCase) as JValue;
			if (token == null || token.Value == null)
				return false;
			switch (token.Type)
			{
				case JTokenType.Boolean:
					value = (bool)token.Value ? 1d : 0d;
					return true;
				case JTokenType.Integer:
				case JTokenType.Float:
					value = Convert.ToDouble(token.Value, CultureInfo.InvariantCulture);
					return !double.IsNaN(value) && !double.IsInfinity(value);
				case JTokenType.String:
					return double.TryParse((string)token.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
				default:
					return false;
			}
		}

		private static double Clamp(double value, double min, double max) => Math.Max(min, Math.Min(max, value));

		private static int ClampInt(double value, int min, int max) => (int)Math.Round(Clamp(value, min, max));
	}
}
