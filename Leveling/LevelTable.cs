using AdjustableLeveling.Settings;
using AdjustableLeveling.Utility;
using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem.ComponentInterfaces;

namespace AdjustableLeveling.Leveling
{
	/// <summary>
	/// Total XP needed for each character level. Built from the model below this mod (the game's or an
	/// overhaul's) unless the custom curve is switched on, and rebuilt whenever a setting it depends on changes.
	/// </summary>
	internal sealed class LevelTable
	{
		public const int HighestSupportedLevel = 1024;

		private int[] _required;
		private bool _custom;
		private bool _faster;
		private int _curveBase;
		private float _curveExponent;
		private int _maxLevelSetting;
		private bool _refitting;

		/// <summary>The highest level the model below this mod can reach on its own.</summary>
		public int GameMaxLevel { get; private set; }

		/// <summary>The highest level in effect, before the limit of what fits in the game's XP counter.</summary>
		public int MaxLevel => _required == null ? 0 : _required.Length - 1;

		/// <summary>The highest level whose XP requirement fits in the game's XP counter.</summary>
		public int HighestReachableLevel { get; private set; }

		public int Get(CharacterDevelopmentModel inner, int level)
		{
			var settings = MCMSettings.Settings;
			if (settings == null)
				return inner.SkillsRequiredForLevel(level);

			if (_required == null
				|| _custom != settings.UseCustomLevelCurve
				|| _faster != settings.UseFasterLevelingCurve
				|| _curveBase != settings.CustomCurveBase
				|| _curveExponent != settings.CustomCurveExponent
				|| _maxLevelSetting != settings.Changed(GameValues.MaxCharacterLevel))
				Build(inner, settings);

			if (level < 0)
				return 0;
			if (level >= _required.Length)
				return inner.GetMaxSkillPoint();
			return _required[level];
		}

		private void Build(CharacterDevelopmentModel inner, MCMSettings settings)
		{
			// A rebuild means a setting changed while the table was in use.
			var rebuilt = _required != null;
			_custom = settings.UseCustomLevelCurve;
			_faster = settings.UseFasterLevelingCurve;
			_curveBase = settings.CustomCurveBase;
			_curveExponent = settings.CustomCurveExponent;
			_maxLevelSetting = settings.Changed(GameValues.MaxCharacterLevel);

			// "Unreachable" is whatever the model below reports as the largest possible XP total.
			var unreachable = inner.GetMaxSkillPoint();

			// Read the curve of the model below, up to the level where it reports "unreachable".
			var game = new List<int>();
			for (var level = 0; level <= HighestSupportedLevel; level++)
			{
				int value;
				try
				{
					value = inner.SkillsRequiredForLevel(level);
				}
				catch
				{
					break;
				}
				if (level > 0 && (value >= unreachable || value < game[level - 1]))
					break;
				game.Add(value);
			}
			if (game.Count == 0)
				game.Add(0);
			GameMaxLevel = game.Count - 1;

			var maxLevel = _maxLevelSetting > 0 ? _maxLevelSetting : GameMaxLevel;
			maxLevel = Math.Max(1, Math.Min(HighestSupportedLevel, maxLevel));

			var required = new int[maxLevel + 1];
			var limit = (double)unreachable - 1d;
			double total = 0d;

			if (_custom || _faster)
			{
				// The custom curve wins over the faster curve, which is the fixed curve 500 x Level ^ 2.
				var curveBase = _custom ? Math.Max(1, _curveBase) : 500;
				var exponent = _custom ? Math.Max(0f, _curveExponent) : 2f;
				for (var level = 1; level <= maxLevel; level++)
				{
					total += Math.Max(1d, Math.Floor(curveBase * Math.Pow(level, exponent)));
					required[level] = total >= limit ? unreachable : (int)total;
				}
			}
			else
			{
				// Levels the model below knows are taken from it unchanged. Levels above its maximum continue
				// the curve with the growth of its last two steps.
				double step = 1d;
				double growth = 1d;
				if (GameMaxLevel >= 1)
					step = Math.Max(1d, game[GameMaxLevel] - game[GameMaxLevel - 1]);
				if (GameMaxLevel >= 2)
				{
					var previousStep = (double)game[GameMaxLevel - 1] - game[GameMaxLevel - 2];
					if (previousStep > 0d)
						growth = Math.Max(1d, Math.Min(2d, step / previousStep));
				}

				for (var level = 1; level <= maxLevel; level++)
				{
					if (level <= GameMaxLevel)
					{
						total = game[level];
						required[level] = game[level];
						continue;
					}
					step *= growth;
					total += step;
					required[level] = total >= limit ? unreachable : (int)total;
				}
			}

			HighestReachableLevel = 0;
			for (var level = 1; level <= maxLevel; level++)
			{
				if (required[level] >= unreachable)
					break;
				HighestReachableLevel = level;
			}

			_required = required;
			GeneralUtility.Info(
				$"levels: curve={(_custom ? $"custom ({_curveBase} x level^{_curveExponent:0.##})" : _faster ? "faster (500 x level^2)" : "game")}, " +
				$"game max level={GameMaxLevel}, max level in effect={maxLevel}, highest reachable level={HighestReachableLevel}" +
				(HighestReachableLevel > 0 ? $", total XP for it={required[HighestReachableLevel]}" : ""));

			// The curve changed in a running campaign: fit every hero's XP to its level now, so nobody
			// jumps several levels on the next XP gain. (On loading a campaign this is done separately.)
			if (rebuilt && !_refitting && TaleWorlds.CampaignSystem.Campaign.Current != null && TaleWorlds.Core.Game.Current != null)
			{
				_refitting = true;
				try
				{
					General.AdjustableLeveling.FixHeroXpOutOfBounds(TaleWorlds.Core.Game.Current);
				}
				catch (System.Exception exc)
				{
					GeneralUtility.TraceOnce("refit-failed", $"heroes: fitting xp after a curve change failed: {exc}");
				}
				finally
				{
					_refitting = false;
				}
			}
		}
	}
}
