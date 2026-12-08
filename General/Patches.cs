using AdjustableLeveling.Settings;
using AdjustableLeveling.Utility;
using HarmonyLib;
using Helpers;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace AdjustableLeveling.General
{
	/// <summary>
	/// The XP multipliers. Each one scales a number on its way into (or out of) the game's own code, so
	/// whatever the game or an overhaul does with that number afterwards still happens. Every patch is
	/// applied on its own: if one target is missing in some game version, only that feature is inactive.
	/// </summary>
	internal static class Patches
	{
		private const string HarmonyId = "sy.adjustableleveling";
		private static readonly HashSet<MethodBase> PatchedSmithingMethods = new HashSet<MethodBase>();
		private static Harmony _harmony;

		public static void Apply()
		{
			if (_harmony != null)
				return;
			_harmony = new Harmony(HarmonyId);

			TryPatch(AccessTools.Method(typeof(HeroDeveloper), "AddSkillXp"), prefix: nameof(AddSkillXp_Prefix));
			TryPatch(AccessTools.Method(typeof(HeroDeveloper), "GainRawXp"), prefix: nameof(GainRawXp_Prefix));
			TryPatch(AccessTools.Method(typeof(HeroDeveloper), "GainRawXp"), postfix: nameof(GainRawXp_Postfix));
			TryPatch(AccessTools.Method(typeof(HeroDeveloper), "CheckLevel"), prefix: nameof(CheckLevel_Prefix));
			TryPatch(AccessTools.Method(typeof(HeroDeveloper), "CheckLevel"), postfix: nameof(CheckLevel_Postfix));
			if (DebugTraceUtility.TemporaryVerbose)
			{
				TryPatch(AccessTools.Method(typeof(HeroDeveloper), "AddFocus"), postfix: nameof(AddFocus_Postfix));
				TryPatch(AccessTools.Method(typeof(HeroDeveloper), "AddAttribute"), postfix: nameof(AddAttribute_Postfix));
			}
			TryPatch(AccessTools.Method(typeof(TroopRoster), "AddXpToTroopAtIndex"), prefix: nameof(AddXpToTroopAtIndex_Prefix));
			TryPatch(AccessTools.Method(typeof(MobilePartyHelper), "CanTroopGainXp"), postfix: nameof(CanTroopGainXp_Postfix));
			TryPatch(AccessTools.Method(typeof(CraftingCampaignBehavior), "AddResearchPoints"), prefix: nameof(AddResearchPoints_Prefix));
		}

		/// <summary>
		/// Free build research is calculated by the smithing model. The outermost implementation of the model
		/// that is active in the running campaign is patched, so the multiplier lands exactly once on top of
		/// the base game's or an overhaul's own calculation.
		/// </summary>
		public static void PatchActiveSmithingModel()
		{
			try
			{
				if (_harmony == null)
					Apply();

				var model = Campaign.Current?.Models?.SmithingModel;
				if (model == null)
					return;

				var method = model.GetType()
					.GetMethods(BindingFlags.Public | BindingFlags.Instance)
					.FirstOrDefault(m => m.Name == "GetPartResearchGainForSmithingItem" && m.ReturnType == typeof(int) && m.GetParameters().Length == 3);
				if (method == null)
				{
					GeneralUtility.Info($"patch: '{model.GetType().FullName}' has no GetPartResearchGainForSmithingItem; the free build research multiplier is inactive.");
					return;
				}

				// Harmony needs the method as declared on the type that implements it.
				var parameterTypes = method.GetParameters().Select(p => p.ParameterType).ToArray();
				var target = method.DeclaringType == null
					? method
					: (AccessTools.DeclaredMethod(method.DeclaringType, method.Name, parameterTypes) ?? method);

				if (PatchedSmithingMethods.Contains(target))
					return;
				if (TryPatch(target, postfix: nameof(GetPartResearchGain_Postfix)))
				{
					PatchedSmithingMethods.Add(target);
					GeneralUtility.Info($"patch: free build research hooked on '{target.DeclaringType?.FullName}'.");
				}
			}
			catch (Exception exc)
			{
				GeneralUtility.Error(nameof(PatchActiveSmithingModel), exc);
			}
		}

		private static bool TryPatch(MethodBase target, string prefix = null, string postfix = null)
		{
			var name = prefix ?? postfix;
			if (target == null)
			{
				GeneralUtility.Info($"patch: game method for '{name}' was not found; that feature is inactive.");
				return false;
			}

			try
			{
				_harmony.Patch(
					target,
					prefix: prefix == null ? null : new HarmonyMethod(typeof(Patches), prefix),
					postfix: postfix == null ? null : new HarmonyMethod(typeof(Patches), postfix));
				return true;
			}
			catch (Exception exc)
			{
				GeneralUtility.Info($"patch: '{name}' failed: {exc}");
				return false;
			}
		}

		private static bool IsNeutral(float multiplier) =>
			float.IsNaN(multiplier) || Math.Abs(multiplier - 1f) < 0.0005f;

		#region HERO XP
		private static void AddSkillXp_Prefix(HeroDeveloper __instance, SkillObject skill, ref float rawXp, bool isAffectedByFocusFactor)
		{
			try
			{
				// Without the focus factor this is not earned XP but the game setting a skill to an exact
				// level (character creation, "+10 skill" rewards, cheats). Scaling it would make those miss.
				if (!isAffectedByFocusFactor || rawXp <= 0f)
					return;

				var settings = MCMSettings.Settings;
				if (settings == null)
					return;

				var modifier = settings.GetSkillModifier(skill, __instance?.Hero);

				// TEMP-LOG: every skill XP gain of the player's side, with what the game will do with it.
				if (DebugTraceUtility.TemporaryVerbose && __instance != null && IsPlayerSide(__instance.Hero))
				{
					var hero = __instance.Hero;
					var rate = __instance.GetFocusFactor(skill);
					var model = Campaign.Current.Models.CharacterDevelopmentModel;
					var limit = model.CalculateLearningLimit(hero.CharacterAttributes, __instance.GetFocus(skill), skill).ResultNumber;
					var scaled = IsNeutral(modifier) ? rawXp : rawXp * Math.Max(0f, modifier);
					GeneralUtility.TraceThrottled(
						$"skill-detail:{hero.StringId}:{skill?.StringId}",
						$"skill gain: hero='{hero.Name}' skill='{skill?.StringId}' level={hero.GetSkillValue(skill)} focus={__instance.GetFocus(skill)} " +
						$"learning limit={limit:0.#} learning rate=x{rate:0.###} | raw xp={rawXp:0.###} x mod {modifier:0.###} = {scaled:0.###}, to skill={scaled * rate:0.###}, to level xp={scaled:0.###} x level mod {settings.LevelXPModifier:0.###}",
						2f);
				}

				if (IsNeutral(modifier))
					return;

				var original = rawXp;
				rawXp *= Math.Max(0f, modifier);
				GeneralUtility.TraceThrottled(
					$"skill-xp:{__instance?.Hero?.StringId}:{skill?.StringId}",
					$"skill xp: hero='{__instance?.Hero?.Name}' skill='{skill?.StringId}' xp={original:0.###}->{rawXp:0.###} (x{modifier:0.###})",
					0.5f);
			}
			catch (Exception exc)
			{
				GeneralUtility.TraceOnce("skill-xp-failed", $"skill xp: failed: {exc}");
			}
		}

		private static void GainRawXp_Prefix(HeroDeveloper __instance, ref float rawXp)
		{
			try
			{
				var settings = MCMSettings.Settings;
				if (settings == null || IsNeutral(settings.LevelXPModifier))
					return;

				var original = rawXp;
				rawXp *= Math.Max(0f, settings.LevelXPModifier);
				GeneralUtility.TraceThrottled(
					$"level-xp:{__instance?.Hero?.StringId}",
					$"level xp: hero='{__instance?.Hero?.Name}' xp={original:0.###}->{rawXp:0.###} (x{settings.LevelXPModifier:0.###})",
					0.5f);
			}
			catch (Exception exc)
			{
				GeneralUtility.TraceOnce("level-xp-failed", $"level xp: failed: {exc}");
			}
		}
		#endregion

		#region LEVEL LOG
		// These only read values and write to the log; they change nothing in the game.

		/// <summary>
		/// One line that shows where a hero stands on the level curve in effect: its level, its total XP, the
		/// XP that level and the next one need, and whether the three agree.
		/// </summary>
		public static string DescribeLevel(Hero hero)
		{
			var model = Campaign.Current?.Models?.CharacterDevelopmentModel;
			var developer = hero?.HeroDeveloper;
			if (model == null || developer == null)
				return "no data";

			var level = hero.Level;
			var totalXp = developer.TotalXp;
			var unreachable = model.GetMaxSkillPoint();
			var current = model.SkillsRequiredForLevel(level);
			var next = model.SkillsRequiredForLevel(level + 1);
			var nextReachable = next < unreachable;

			var text = $"level={level} total xp={totalXp:N0}, level {level} needs {current:N0}, ";
			if (nextReachable)
			{
				var span = Math.Max(1L, (long)next - current);
				var progress = Math.Max(0d, Math.Min(100d, 100d * ((long)totalXp - current) / span));
				text += $"level {level + 1} needs {next:N0} (step {span:N0}, {Math.Max(0L, (long)next - totalXp):N0} to go, {progress:0.#}% done)";
			}
			else
			{
				text += $"level {level + 1} is not reachable (maximum level)";
			}

			var fits = totalXp >= current && (!nextReachable || totalXp < next);
			return text + (fits ? " -> OK, matches the level curve" : " -> MISMATCH, level and total xp do not fit the level curve");
		}

		private static bool IsPlayerSide(Hero hero)
		{
			try
			{
				if (hero == null || Campaign.Current == null)
					return false;
				return hero == Hero.MainHero || (hero.Clan != null && hero.Clan == Clan.PlayerClan);
			}
			catch
			{
				return false;
			}
		}

		// State: level, unspent focus points, unspent attribute points before the game checks for level ups.
		private static void CheckLevel_Prefix(HeroDeveloper __instance, out int[] __state)
		{
			__state = null;
			try
			{
				if (__instance?.Hero != null)
					__state = new[] { __instance.Hero.Level, __instance.UnspentFocusPoints, __instance.UnspentAttributePoints };
			}
			catch
			{
			}
		}

		private static void CheckLevel_Postfix(HeroDeveloper __instance, int[] __state)
		{
			try
			{
				var hero = __instance?.Hero;
				if (hero == null || __state == null || hero.Level == __state[0])
					return;

				// The player's own clan is always written; everyone else only with logging enabled.
				var playerSide = IsPlayerSide(hero);
				var line = $"level up: hero='{hero.Name}' ({hero.StringId}) level {__state[0]}->{hero.Level}: {DescribeLevel(hero)}";
				if (playerSide)
					GeneralUtility.Info(line);
				else
					GeneralUtility.Trace(line);

				// TEMP-LOG: the points handed out for these levels, against what the settings say.
				if (DebugTraceUtility.TemporaryVerbose && playerSide)
				{
					var model = Campaign.Current.Models.CharacterDevelopmentModel;
					var focusPerLevel = model.FocusPointsPerLevel;
					var levelsPerAttribute = Math.Max(1, model.LevelsPerAttributePoint);
					var expectedFocus = 0;
					var expectedAttributes = 0;
					for (var level = __state[0] + 1; level <= hero.Level; level++)
					{
						expectedFocus += focusPerLevel;
						if (level % levelsPerAttribute == 0)
							expectedAttributes++;
					}
					var gotFocus = __instance.UnspentFocusPoints - __state[1];
					var gotAttributes = __instance.UnspentAttributePoints - __state[2];
					var ok = gotFocus == expectedFocus && gotAttributes == expectedAttributes;
					var settings = MCMSettings.Settings;
					GeneralUtility.Trace(
						$"level up points: hero='{hero.Name}' focus points +{gotFocus} (expected +{expectedFocus}: {focusPerLevel} per level; setting {settings?.FocusPointsPerLevel}), " +
						$"attribute points +{gotAttributes} (expected +{expectedAttributes}: one every {levelsPerAttribute} level(s); setting {settings?.LevelsPerAttributePoint}) | " +
						$"unspent now: focus {__instance.UnspentFocusPoints}, attribute {__instance.UnspentAttributePoints} -> {(ok ? "OK, matches the settings" : "MISMATCH")}");
				}
			}
			catch (Exception exc)
			{
				GeneralUtility.TraceOnce("level-up-log-failed", $"level up: log failed: {exc}");
			}
		}

		// TEMP-LOG: a focus point was put into a skill (the character screen applies them when it is closed with Done).
		private static void AddFocus_Postfix(HeroDeveloper __instance, SkillObject skill, int changeAmount)
		{
			try
			{
				var hero = __instance?.Hero;
				if (!DebugTraceUtility.TemporaryVerbose || hero == null || skill == null || !IsPlayerSide(hero))
					return;

				var model = Campaign.Current.Models.CharacterDevelopmentModel;
				var focus = __instance.GetFocus(skill);
				var max = model.MaxFocusPerSkill;
				var limit = model.CalculateLearningLimit(hero.CharacterAttributes, focus, skill).ResultNumber;
				GeneralUtility.Trace(
					$"focus: hero='{hero.Name}' skill='{skill.StringId}' +{changeAmount} -> focus {focus} of max {max} (setting {MCMSettings.Settings?.MaxFocusPerSkill}), " +
					$"learning limit now {limit:0.#}, learning rate x{__instance.GetFocusFactor(skill):0.###}, unspent focus {__instance.UnspentFocusPoints}" +
					$" -> {(focus <= max ? (focus > 5 ? "OK, above the game's normal 5" : "OK") : "MISMATCH, above the maximum")}");
			}
			catch (Exception exc)
			{
				GeneralUtility.TraceOnce("focus-log-failed", $"focus: log failed: {exc}");
			}
		}

		// TEMP-LOG: an attribute point was spent.
		private static void AddAttribute_Postfix(HeroDeveloper __instance, CharacterAttribute attrib, int changeAmount)
		{
			try
			{
				var hero = __instance?.Hero;
				if (!DebugTraceUtility.TemporaryVerbose || hero == null || attrib == null || !IsPlayerSide(hero))
					return;

				var max = Campaign.Current.Models.CharacterDevelopmentModel.MaxAttribute;
				var value = hero.GetAttributeValue(attrib);
				GeneralUtility.Trace(
					$"attribute: hero='{hero.Name}' attribute='{attrib.StringId}' +{changeAmount} -> {value} of max {max} (setting {MCMSettings.Settings?.MaxAttribute}), unspent attribute {__instance.UnspentAttributePoints}" +
					$" -> {(value <= max ? (value > 10 ? "OK, above the game's normal 10" : "OK") : "MISMATCH, above the maximum")}");
			}
			catch (Exception exc)
			{
				GeneralUtility.TraceOnce("attribute-log-failed", $"attribute: log failed: {exc}");
			}
		}

		private static void GainRawXp_Postfix(HeroDeveloper __instance, float rawXp)
		{
			try
			{
				var settings = MCMSettings.Settings;
				if (settings == null || (!settings.EnableLogging && !DebugTraceUtility.TemporaryVerbose))
					return;

				var hero = __instance?.Hero;
				if (hero == null || hero != Hero.MainHero)
					return;

				GeneralUtility.TraceThrottled(
					"level-progress",
					$"level progress: hero='{hero.Name}' gained {rawXp:0.#} xp: {DescribeLevel(hero)}",
					5f);
			}
			catch (Exception exc)
			{
				GeneralUtility.TraceOnce("level-progress-failed", $"level progress: log failed: {exc}");
			}
		}
		#endregion

		#region TROOP XP
		private static void AddXpToTroopAtIndex_Prefix(ref int xpAmount)
		{
			var settings = MCMSettings.Settings;
			// TEMP-LOG: shows troop XP arriving even while the multiplier is neutral.
			if (DebugTraceUtility.TemporaryVerbose && settings != null && IsNeutral(settings.TroopXPModifier))
				GeneralUtility.TraceThrottled("troop-xp-neutral", $"troop xp: {xpAmount} (x1, unchanged)", 5f);

			if (settings == null || IsNeutral(settings.TroopXPModifier) || settings.TroopXPModifier <= 0f)
				return;

			var original = xpAmount;
			xpAmount = MathF.Round(xpAmount * settings.TroopXPModifier);
			GeneralUtility.TraceThrottled("troop-xp", $"troop xp: {original}->{xpAmount} (x{settings.TroopXPModifier:0.###})", 0.5f);
		}

		/// <summary>
		/// The game hands out shared XP in proportion to how much each troop can still take. As the amount is
		/// multiplied on its way into the roster, the room that is left has to shrink by the same factor.
		/// </summary>
		private static void CanTroopGainXp_Postfix(ref int gainableMaxXp)
		{
			var settings = MCMSettings.Settings;
			if (settings == null || IsNeutral(settings.TroopXPModifier) || settings.TroopXPModifier <= 0f)
				return;

			gainableMaxXp = MathF.Round(gainableMaxXp / settings.TroopXPModifier);
		}
		#endregion

		#region SMITHING RESEARCH
		private static void AddResearchPoints_Prefix(ref int researchPoints)
		{
			var settings = MCMSettings.Settings;
			if (settings == null || IsNeutral(settings.SmithingResearchModifier) || settings.SmithingResearchModifier <= 0f)
				return;

			var original = researchPoints;
			researchPoints = MathF.Round(researchPoints * settings.SmithingResearchModifier);
			GeneralUtility.TraceThrottled("research", $"research: points={original}->{researchPoints} (x{settings.SmithingResearchModifier:0.###})", 0.5f);
		}

		// Positional, because an overhaul's model may name the parameters differently: (item, hero, isFreeBuild).
		private static void GetPartResearchGain_Postfix(bool __2, ref int __result)
		{
			if (!__2)
				return;
			var settings = MCMSettings.Settings;
			if (settings == null || IsNeutral(settings.SmithingFreeBuildResearchModifier))
				return;

			var original = __result;
			__result = Math.Max(0, MathF.Round(__result * Math.Max(0f, settings.SmithingFreeBuildResearchModifier)));
			GeneralUtility.TraceThrottled("research-free", $"research (free build): points={original}->{__result} (x{settings.SmithingFreeBuildResearchModifier:0.###})", 0.5f);
		}
		#endregion
	}
}
