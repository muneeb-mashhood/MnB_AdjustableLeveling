using AdjustableLeveling.Settings;
using AdjustableLeveling.Utility;
using System;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.GameComponents;
using TaleWorlds.Core;
using TaleWorlds.Localization;

namespace AdjustableLeveling.Leveling
{
	/// <summary>
	/// Sits on top of whichever character development model was loaded before this mod: the base game's,
	/// War Sails', or an overhaul's (TAOM, The Old Realms, ...). Everything is passed through to that model,
	/// and a value is only changed where a setting was moved away from its default (x1.00 for multipliers,
	/// the game's own value for plain numbers).
	/// </summary>
	public sealed class AdjustableCharacterDevelopmentModel : CharacterDevelopmentModel
	{
		private static readonly TextObject AttributeEffectText = new TextObject("{=jlrvzwFb}Attribute Effect");
		private static readonly TextObject SkillFocusText = new TextObject("{=MRktqZwu}Skill Focus");
		private static readonly TextObject OverLimitText = new TextObject("{=bcA7ZuyO}Learning Limit Exceeded");
		private static readonly TextObject BaseLimitText = new TextObject("{=adjlvl_text_BaseLearningLimit}Base Learning Limit");

		private readonly LevelTable _levels = new LevelTable();
		private CharacterDevelopmentModel _fallback;

		/// <summary>The model this one builds on.</summary>
		public CharacterDevelopmentModel Inner
		{
			get
			{
				var inner = BaseModel;
				if (inner != null)
					return inner;
				return _fallback ?? (_fallback = new DefaultCharacterDevelopmentModel());
			}
		}

		internal LevelTable Levels => _levels;

		/// <summary>The highest level the model below this mod can reach on its own.</summary>
		internal int GameMaxLevel
		{
			get
			{
				SkillsRequiredForLevel(1);
				return _levels.GameMaxLevel;
			}
		}

		private static MCMSettings Settings => MCMSettings.Settings;

		/// <summary>
		/// The setting replaces the game's value.
		/// </summary>
		private static int Override(int gameValue, string key)
		{
			var hardValue = Settings?.Changed(key) ?? 0;
			return hardValue > 0 ? hardValue : gameValue;
		}

		#region PLAIN NUMBERS
		public override int MaxAttribute => Override(Inner.MaxAttribute, GameValues.MaxAttribute);
		public override int MaxFocusPerSkill => Override(Inner.MaxFocusPerSkill, GameValues.MaxFocusPerSkill);
		public override int FocusPointsPerLevel => Override(Inner.FocusPointsPerLevel, GameValues.FocusPointsPerLevel);
		public override int FocusPointsAtStart => Override(Inner.FocusPointsAtStart, GameValues.FocusPointsAtStart);
		public override int AttributePointsAtStart => Override(Inner.AttributePointsAtStart, GameValues.AttributePointsAtStart);
		public override int LevelsPerAttributePoint => Override(Inner.LevelsPerAttributePoint, GameValues.LevelsPerAttributePoint);
		#endregion

		#region PASSED THROUGH UNCHANGED
		public override int MaxSkillRequiredForEpicPerkBonus => Inner.MaxSkillRequiredForEpicPerkBonus;
		public override int MinSkillRequiredForEpicPerkBonus => Inner.MinSkillRequiredForEpicPerkBonus;

		public override int GetMaxSkillPoint() => Inner.GetMaxSkillPoint();
		public override int GetXpRequiredForSkillLevel(int skillLevel) => Inner.GetXpRequiredForSkillLevel(skillLevel);
		public override int GetSkillLevelChange(Hero hero, SkillObject skill, float skillXp) => Inner.GetSkillLevelChange(hero, skill, skillXp);
		public override int GetXpAmountForSkillLevelChange(Hero hero, SkillObject skill, int skillLevelChange) => Inner.GetXpAmountForSkillLevelChange(hero, skill, skillLevelChange);
		public override void GetTraitLevelForTraitXp(Hero hero, TraitObject trait, int newValue, out int traitLevel, out int traitXp) => Inner.GetTraitLevelForTraitXp(hero, trait, newValue, out traitLevel, out traitXp);
		public override int GetTraitXpRequiredForTraitLevel(TraitObject trait, int traitLevel) => Inner.GetTraitXpRequiredForTraitLevel(trait, traitLevel);
		public override SkillObject GetNextSkillToAddFocus(Hero hero) => Inner.GetNextSkillToAddFocus(hero);
		public override CharacterAttribute GetNextAttributeToUpgrade(Hero hero) => Inner.GetNextAttributeToUpgrade(hero);
		public override PerkObject GetNextPerkToChoose(Hero hero, PerkObject perk) => Inner.GetNextPerkToChoose(hero, perk);
		#endregion

		#region CHARACTER LEVELS
		public override int SkillsRequiredForLevel(int level)
		{
			try
			{
				return _levels.Get(Inner, level);
			}
			catch (Exception exc)
			{
				GeneralUtility.TraceOnce("levels-failed", $"levels: failed, using the game's value: {exc}");
				return Inner.SkillsRequiredForLevel(level);
			}
		}
		#endregion

		#region LEARNING LIMIT
		public override ExplainedNumber CalculateLearningLimit(IReadOnlyPropertyOwner<CharacterAttribute> characterAttributes, int focusValue, SkillObject skill, bool includeDescriptions = false)
		{
			var settings = Settings;
			if (settings == null || IsLearningLimitNeutral(settings))
				return Inner.CalculateLearningLimit(characterAttributes, focusValue, skill, includeDescriptions);

			GetLimitParts(settings, characterAttributes, focusValue, skill, out var basePart, out var attributePart, out var focusPart);

			var result = new ExplainedNumber(0f, includeDescriptions, null);
			if (basePart != 0f)
				result.Add(basePart, BaseLimitText);
			result.Add(attributePart, AttributeEffectText);
			result.Add(focusPart, SkillFocusText);
			result.LimitMin(0f);
			return result;
		}

		private static bool IsLearningLimitNeutral(MCMSettings settings) =>
			settings.BaseLearningLimit == 0
			&& settings.LearningLimitIncreasePerAttributePoint == GameValues.LearningLimitPerAttributePoint
			&& settings.LearningLimitIncreasePerFocusPoint == GameValues.LearningLimitPerFocusPoint;

		/// <summary>
		/// Splits the learning limit of the model below into its attribute part and its focus part without
		/// knowing its formula: the limit with no focus points is the attribute part, the rest is the focus part.
		/// </summary>
		private void GetLimitParts(MCMSettings settings, IReadOnlyPropertyOwner<CharacterAttribute> characterAttributes, int focusValue, SkillObject skill, out float basePart, out float attributePart, out float focusPart)
		{
			var inner = Inner;
			var withoutFocus = inner.CalculateLearningLimit(characterAttributes, 0, skill).ResultNumber;
			var withFocus = focusValue == 0 ? withoutFocus : inner.CalculateLearningLimit(characterAttributes, focusValue, skill).ResultNumber;

			// The settings are amounts per point, with the base game's amounts as defaults. Applied as a
			// proportion of those, so an overhaul with other amounts is scaled instead of overwritten.
			basePart = settings.BaseLearningLimit;
			attributePart = withoutFocus * Math.Max(0, settings.LearningLimitIncreasePerAttributePoint) / GameValues.LearningLimitPerAttributePoint;
			focusPart = (withFocus - withoutFocus) * Math.Max(0, settings.LearningLimitIncreasePerFocusPoint) / GameValues.LearningLimitPerFocusPoint;
		}
		#endregion

		#region LEARNING RATE
		public override ExplainedNumber CalculateLearningRate(IReadOnlyPropertyOwner<CharacterAttribute> characterAttributes, int focusValue, int skillValue, SkillObject skill, bool includeDescriptions = false)
		{
			var settings = Settings;
			if (settings == null)
				return Inner.CalculateLearningRate(characterAttributes, focusValue, skillValue, skill, includeDescriptions);

			// The model below asks the active model (this one) for the learning limit, so its rate already
			// follows an adjusted limit.
			var result = settings.UseSmoothLearningRate
				? CalculateSmoothLearningRate(settings, characterAttributes, focusValue, skillValue, skill, includeDescriptions)
				: Inner.CalculateLearningRate(characterAttributes, focusValue, skillValue, skill, includeDescriptions);

			if (settings.MinLearningRate > 0f)
				result.LimitMin(Math.Max(result.LimitMinValue, settings.MinLearningRate));
			if (settings.MaxLearningRate > 0f)
				result.LimitMax(Math.Min(result.LimitMaxValue, Math.Max(settings.MaxLearningRate, settings.MinLearningRate)));
			return result;
		}

		/// <summary>
		/// The learning rate of Adjustable Leveling 1.x: full speed at skill 0, falling in a straight line
		/// until the focus part of the limit is used up, then fading out over the attribute part.
		/// </summary>
		private ExplainedNumber CalculateSmoothLearningRate(MCMSettings settings, IReadOnlyPropertyOwner<CharacterAttribute> characterAttributes, int focusValue, int skillValue, SkillObject skill, bool includeDescriptions)
		{
			GetLimitParts(settings, characterAttributes, focusValue, skill, out var basePart, out var attributePart, out var focusPart);
			var attributeValue = GetAverageAttributeValue(characterAttributes, skill);

			var focusMax = basePart + focusPart;
			var finalMax = focusMax + attributePart;

			var result = new ExplainedNumber(0f, includeDescriptions, null);
			if (focusMax > 0f && skillValue < focusMax)
			{
				var factor = 1f - skillValue / focusMax;
				result.Add((0.25f + 0.5f * factor) * attributeValue, AttributeEffectText);
				result.Add((0.50f + factor) * focusValue, SkillFocusText);
			}
			else if (attributePart > 0f && skillValue < finalMax)
			{
				var factor = 1f - (skillValue - focusMax) / attributePart;
				result.Add(0.25f * factor * attributeValue, AttributeEffectText);
				result.Add(0.50f * factor * focusValue, SkillFocusText);
			}
			else
			{
				result.Add(-1f, OverLimitText);
			}

			result.LimitMin(0f);
			return result;
		}

		private static float GetAverageAttributeValue(IReadOnlyPropertyOwner<CharacterAttribute> characterAttributes, SkillObject skill)
		{
			var attributes = skill?.Attributes;
			if (characterAttributes == null || attributes == null || attributes.Length == 0)
				return 0f;

			var total = 0f;
			foreach (var attribute in attributes)
				total += characterAttributes.GetPropertyValue(attribute);
			return total / attributes.Length;
		}
		#endregion
	}
}
