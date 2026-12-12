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
			}
			catch (Exception exc)
			{
				GeneralUtility.TraceOnce("level-up-log-failed", $"level up: log failed: {exc}");
			}
		}

		private static void GainRawXp_Postfix(HeroDeveloper __instance, float rawXp)
		{
			try
			{
				var settings = MCMSettings.Settings;
				if (settings == null || !settings.EnableLogging)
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
