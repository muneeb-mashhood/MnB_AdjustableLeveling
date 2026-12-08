using AdjustableLeveling.Utility;
using MCM.Abstractions;
using MCM.Abstractions.Base;
using MCM.Abstractions.Base.Global;
using MCM.Abstractions.Base.PerCampaign;
using MCM.Abstractions.FluentBuilder;
using MCM.Common;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace AdjustableLeveling.Settings
{
	public enum SkillUserEnum
	{
		Player,
		NPC,
		Clan,
		Companion,
	}

	/// <summary>
	/// All settings start neutral: multipliers are x1.00 and hard values are 0, which means "use the value
	/// of the game or of the overhaul that is loaded". A fresh install therefore changes nothing.
	/// </summary>
	public class MCMSettings
	{
		#region CONSTANTS
		// "_v2": the settings of 1.x had a different meaning (fixed values instead of "0 = game value"),
		// so they must not be picked up by this version.
		public const string Id = "AdjustableLeveling_v2";
		public const string DisplayName = "Adjustable Leveling";
		public const string FolderName = "AdjustableLeveling";
		public const string FormatType = "json";

		public const string PlayerTag = "Player_";
		public const string NPCTag = "NPC_";
		public const string ClanTag = "Clan_";
		public const string CompanionTag = "Companion_";

		private const string CharacterGroup = "{=adjlvl_group_CharacterLeveling}Character Leveling";
		private const string SkillGroup = "{=adjlvl_group_SkillLeveling}Skill Leveling";
		private const string PlayerSkillsGroup = SkillGroup + "/{=adjlvl_group_PlayerSkills}Player Skills";
		private const string NPCSkillsGroup = SkillGroup + "/{=adjlvl_group_NPCSkills}NPC Skills";
		private const string ClanSkillsGroup = SkillGroup + "/{=adjlvl_group_ClanSkills}Clan Member Skills";
		private const string CompanionSkillsGroup = SkillGroup + "/{=adjlvl_group_CompanionSkills}Companion Skills";
		private const string TroopGroup = "{=adjlvl_group_Troops}Troops";
		private const string SmithingGroup = "{=adjlvl_group_SmithingResearch}Smithing Research";
		private const string OtherGroup = "{=adjlvl_group_Other}Logs and Reset";

		private const string PlayerSkillHint = "{=adjlvl_hint_PlayerSkillSpecific}Multiplies the XP the player gains in this skill, on top of the Player Skill XP Multiplier. [Default: 1.00]";
		private const string NPCSkillHint = "{=adjlvl_hint_NPCSkillSpecific}Multiplies the XP NPCs gain in this skill, on top of the NPC Skill XP Multiplier. Clan members and companions have their own. [Default: 1.00]";
		private const string ClanSkillHint = "{=adjlvl_hint_ClanSkillSpecific}Multiplies the XP clan members gain in this skill, on top of the Clan Skill XP Multiplier. [Default: 1.00]";
		private const string CompanionSkillHint = "{=adjlvl_hint_CompanionSkillSpecific}Multiplies the XP companions gain in this skill, on top of the Companion Skill XP Multiplier. [Default: 1.00]";
		#endregion

		#region PROPERTIES
		public static MCMSettings Settings { get; set; }

		public FluentGlobalSettings GlobalSettings { get; private set; }
		public FluentPerCampaignSettings PerCampaignSettings { get; private set; }

		#region CHARACTER LEVELING
		public bool UseCustomLevelCurve { get; set; }
		public int CustomCurveBase { get; set; }
		public float CustomCurveExponent { get; set; }
		public int MaxCharacterLevel { get; set; }
		public float LevelXPModifier { get; set; }

		public int LevelsPerAttributePoint { get; set; }
		public int FocusPointsPerLevel { get; set; }
		public int MaxAttribute { get; set; }
		public int MaxFocusPerSkill { get; set; }
		public int AttributePointsAtStart { get; set; }
		public int FocusPointsAtStart { get; set; }
		#endregion

		#region SKILL LEVELING
		public float LearningLimitAttributeMultiplier { get; set; }
		public float LearningLimitFocusMultiplier { get; set; }
		public int BaseLearningLimit { get; set; }

		public bool UseSmoothLearningRate { get; set; }
		public float MinLearningRate { get; set; }
		public float MaxLearningRate { get; set; }

		public float PlayerSkillXPModifier { get; set; }
		public float NPCSkillXPModifier { get; set; }
		public float ClanSkillXPModifier { get; set; }
		public float CompanionSkillXPModifier { get; set; }

		/// <summary>Per-skill multipliers, keyed by user tag + skill id, e.g. "Player_OneHanded".</summary>
		public Dictionary<string, float> SkillXPModifiers { get; } = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
		#endregion

		#region TROOPS, SMITHING, OTHER
		public float TroopXPModifier { get; set; }

		public float SmithingResearchModifier { get; set; }
		public float SmithingFreeBuildResearchModifier { get; set; }

		public bool EnableLogging { get; set; }
		public Action OpenLogFolderAction { get; set; }
		public Action ResetAllValuesAction { get; set; }
		#endregion
		#endregion

		#region FIELDS
		private readonly ISettingsBuilder _settingsBuilder;
		private readonly HashSet<string> _skillIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		private ISettingsPropertyGroupBuilder _playerSkillsGroupBuilder;
		private ISettingsPropertyGroupBuilder _npcSkillsGroupBuilder;
		private ISettingsPropertyGroupBuilder _clanSkillsGroupBuilder;
		private ISettingsPropertyGroupBuilder _companionSkillsGroupBuilder;
		private int _skillOrder = 0;
		#endregion

		#region DEFAULTS
		/// <summary>
		/// The one place the defaults are defined. Used when the settings are created and by the reset button.
		/// </summary>
		public void ApplyDefaults()
		{
			UseCustomLevelCurve = false;
			CustomCurveBase = 25;
			CustomCurveExponent = 3f;
			MaxCharacterLevel = 0;
			LevelXPModifier = 1f;

			LevelsPerAttributePoint = 0;
			FocusPointsPerLevel = 0;
			MaxAttribute = 0;
			MaxFocusPerSkill = 0;
			AttributePointsAtStart = 0;
			FocusPointsAtStart = 0;

			LearningLimitAttributeMultiplier = 1f;
			LearningLimitFocusMultiplier = 1f;
			BaseLearningLimit = 0;

			UseSmoothLearningRate = false;
			MinLearningRate = 0f;
			MaxLearningRate = 0f;

			PlayerSkillXPModifier = 1f;
			NPCSkillXPModifier = 1f;
			ClanSkillXPModifier = 1f;
			CompanionSkillXPModifier = 1f;
			foreach (var key in new List<string>(SkillXPModifiers.Keys))
				SkillXPModifiers[key] = 1f;

			TroopXPModifier = 1f;

			SmithingResearchModifier = 1f;
			SmithingFreeBuildResearchModifier = 1f;

			EnableLogging = false;
		}
		#endregion

		#region CONSTRUCTORS
		public MCMSettings(IEnumerable<SkillInfo> skills)
		{
			ApplyDefaults();
			OpenLogFolderAction = OpenLogFolder;
			ResetAllValuesAction = ShowResetAllConfirmation;

			var groupOrder = 0;
			_settingsBuilder = BaseSettingsBuilder.Create(Id, DisplayName)
				.SetFormat(FormatType)
				.SetFolderName(FolderName)
				.SetSubFolder(string.Empty)

				.CreateGroup(CharacterGroup, g =>
				{
					var order = 0;
					g.SetGroupOrder(groupOrder++);
					AddInt(g, nameof(MaxCharacterLevel), "{=adjlvl_name_MaxCharacterLevel}Maximum Character Level", 0, 1024, () => MaxCharacterLevel, v => MaxCharacterLevel = v, order++,
						"{=adjlvl_hint_MaxCharacterLevel}Highest level a character can reach. 0 uses the game's value (62 in the base game). The game stores XP as a whole number of at most about 2.1 billion, and the base game's curve already needs most of that for level 62, so higher levels are only reachable with the custom level curve below. [Default: 0]");
					AddFloat(g, nameof(LevelXPModifier), "{=adjlvl_name_CharacterLevelXPModifier}Character Level XP Multiplier", 0.01f, 100f, () => LevelXPModifier, v => LevelXPModifier = v, order++,
						"{=adjlvl_hint_CharacterLevelXPModifier}Multiplies the XP that counts toward character levels. Skill XP is not changed by this. [Default: 1.00]");

					AddBool(g, nameof(UseCustomLevelCurve), "{=adjlvl_name_CustomLevelCurve}Use Custom Level Curve", () => UseCustomLevelCurve, v => UseCustomLevelCurve = v, order++,
						"{=adjlvl_hint_CustomLevelCurve}OFF: levels need the XP the game (or the loaded overhaul) asks for. ON: the XP for each next level is Base x Level ^ Exponent, set below. WARNING: make a backup save first. When this is changed in a running campaign, heroes keep their level, and a hero whose XP does not fit that level any more restarts halfway to the next level. [Default: OFF]");
					AddInt(g, nameof(CustomCurveBase), "{=adjlvl_name_CustomCurveBase}Custom Curve: Base", 1, 100000, () => CustomCurveBase, v => CustomCurveBase = v, order++,
						"{=adjlvl_hint_CustomCurveBase}Only used with the custom level curve. XP needed to go from level N-1 to level N is Base x N ^ Exponent. 25 with exponent 3 needs 95 million XP in total for level 62; 500 with exponent 2 needs 41 million. [Default: 25]");
					AddFloat(g, nameof(CustomCurveExponent), "{=adjlvl_name_CustomCurveExponent}Custom Curve: Exponent", 0f, 6f, () => CustomCurveExponent, v => CustomCurveExponent = v, order++,
						"{=adjlvl_hint_CustomCurveExponent}Only used with the custom level curve. Higher values make late levels much more expensive than early ones; 0 makes every level cost the same. Levels whose total XP would pass about 2.1 billion cannot be reached. [Default: 3.00]");

					AddInt(g, nameof(LevelsPerAttributePoint), "{=adjlvl_name_LevelsPerAttributePoint}Levels per Attribute Point", 0, 100, () => LevelsPerAttributePoint, v => LevelsPerAttributePoint = v, order++,
						"{=adjlvl_hint_LevelsPerAttributePoint}Number of level ups needed for one attribute point. 0 uses the game's value (4 in the base game). Only affects future level ups. [Default: 0]");
					AddInt(g, nameof(FocusPointsPerLevel), "{=adjlvl_name_FocusPointsPerLevel}Focus Points per Level", 0, 100, () => FocusPointsPerLevel, v => FocusPointsPerLevel = v, order++,
						"{=adjlvl_hint_FocusPointsPerLevel}Focus points gained with each level. 0 uses the game's value (1 in the base game). [Default: 0]");
					AddInt(g, nameof(MaxAttribute), "{=adjlvl_name_MaxAttributePointsForAttribute}Max Attribute Points per Attribute", 0, 1000, () => MaxAttribute, v => MaxAttribute = v, order++,
						"{=adjlvl_hint_MaxAttributePointsForAttribute}Highest value a single attribute can have. 0 uses the game's value (10 in the base game). [Default: 0]");
					AddInt(g, nameof(MaxFocusPerSkill), "{=adjlvl_name_MaxFocusPointsForSkill}Max Focus Points per Skill", 0, 1000, () => MaxFocusPerSkill, v => MaxFocusPerSkill = v, order++,
						"{=adjlvl_hint_MaxFocusPointsForSkill}Highest number of focus points in a single skill. 0 uses the game's value (5 in the base game). The character screen draws at most 5 points. [Default: 0]");
					AddInt(g, nameof(AttributePointsAtStart), "{=adjlvl_name_AttributePointsAtStart}Attribute Points at Start", 0, 1000, () => AttributePointsAtStart, v => AttributePointsAtStart = v, order++,
						"{=adjlvl_hint_AttributePointsAtStart}Attribute points a newly created hero starts with. This applies to NPCs, not to the player's character creation. 0 uses the game's value (15 in the base game). [Default: 0]");
					AddInt(g, nameof(FocusPointsAtStart), "{=adjlvl_name_FocusPointsAtStart}Focus Points at Start", 0, 1000, () => FocusPointsAtStart, v => FocusPointsAtStart = v, order++,
						"{=adjlvl_hint_FocusPointsAtStart}Focus points a newly created hero starts with. This applies to NPCs, not to the player's character creation. 0 uses the game's value (5 in the base game, 11 with War Sails). [Default: 0]");
				})

				.CreateGroup(SkillGroup, g =>
				{
					var order = 0;
					g.SetGroupOrder(groupOrder++);
					AddFloat(g, nameof(LearningLimitAttributeMultiplier), "{=adjlvl_name_LearningLimitAttribute}Learning Limit from Attributes Multiplier", 0f, 100f, () => LearningLimitAttributeMultiplier, v => LearningLimitAttributeMultiplier = v, order++,
						"{=adjlvl_hint_LearningLimitAttribute}Multiplies the part of a skill's learning limit that comes from attribute points (10 per point above the first in the base game). [Default: 1.00]");
					AddFloat(g, nameof(LearningLimitFocusMultiplier), "{=adjlvl_name_LearningLimitFocus}Learning Limit from Focus Multiplier", 0f, 100f, () => LearningLimitFocusMultiplier, v => LearningLimitFocusMultiplier = v, order++,
						"{=adjlvl_hint_LearningLimitFocus}Multiplies the part of a skill's learning limit that comes from focus points (30 per point in the base game). [Default: 1.00]");
					AddInt(g, nameof(BaseLearningLimit), "{=adjlvl_name_BaseLearningLimit}Base Learning Limit", 0, 1000, () => BaseLearningLimit, v => BaseLearningLimit = v, order++,
						"{=adjlvl_hint_BaseLearningLimit}Added to every skill's learning limit, so skills can be learned to this level without any focus or attribute points. [Default: 0]");

					AddBool(g, nameof(UseSmoothLearningRate), "{=adjlvl_name_SmoothLearningRate}Use Smooth Learning Rate", () => UseSmoothLearningRate, v => UseSmoothLearningRate = v, order++,
						"{=adjlvl_hint_SmoothLearningRate}OFF: the learning rate of the game (or the loaded overhaul) is used. ON: the learning rate of Adjustable Leveling 1.x is used instead. It starts high and falls steadily as the skill approaches its learning limit, instead of staying constant and then dropping to zero. [Default: OFF]");
					AddFloat(g, nameof(MinLearningRate), "{=adjlvl_name_MinLearningRate}Minimum Learning Rate", 0f, 100f, () => MinLearningRate, v => MinLearningRate = v, order++,
						"{=adjlvl_hint_MinLearningRate}The learning rate never falls below this, so with a value above 0 skills keep growing past their learning limit. [Default: 0.00]");
					AddFloat(g, nameof(MaxLearningRate), "{=adjlvl_name_MaxLearningRate}Maximum Learning Rate", 0f, 100f, () => MaxLearningRate, v => MaxLearningRate = v, order++,
						"{=adjlvl_hint_MaxLearningRate}The learning rate never rises above this. 0 means no maximum. [Default: 0.00]");

					AddFloat(g, nameof(PlayerSkillXPModifier), "{=adjlvl_name_PlayerSkillXPModifier}Player Skill XP Multiplier", 0f, 100f, () => PlayerSkillXPModifier, v => PlayerSkillXPModifier = v, order++,
						"{=adjlvl_hint_PlayerSkillXPModifier}Multiplies all skill XP the player character gains. [Default: 1.00]");
					AddFloat(g, nameof(NPCSkillXPModifier), "{=adjlvl_name_NPCSkillXPModifier}NPC Skill XP Multiplier", 0f, 100f, () => NPCSkillXPModifier, v => NPCSkillXPModifier = v, order++,
						"{=adjlvl_hint_NPCSkillXPModifier}Multiplies all skill XP NPCs gain, except clan members and companions. [Default: 1.00]");
					AddFloat(g, nameof(ClanSkillXPModifier), "{=adjlvl_name_ClanSkillXPModifier}Clan Skill XP Multiplier", 0f, 100f, () => ClanSkillXPModifier, v => ClanSkillXPModifier = v, order++,
						"{=adjlvl_hint_ClanSkillXPModifier}Multiplies all skill XP the members of the player's clan gain. [Default: 1.00]");
					AddFloat(g, nameof(CompanionSkillXPModifier), "{=adjlvl_name_CompanionSkillXPModifier}Companion Skill XP Multiplier", 0f, 100f, () => CompanionSkillXPModifier, v => CompanionSkillXPModifier = v, order++,
						"{=adjlvl_hint_CompanionSkillXPModifier}Multiplies all skill XP companions gain. [Default: 1.00]");
				})

				// One slider per skill in each of these; they are filled by AddSkill below.
				.CreateGroup(PlayerSkillsGroup, g => _playerSkillsGroupBuilder = g.SetGroupOrder(groupOrder++))
				.CreateGroup(NPCSkillsGroup, g => _npcSkillsGroupBuilder = g.SetGroupOrder(groupOrder++))
				.CreateGroup(ClanSkillsGroup, g => _clanSkillsGroupBuilder = g.SetGroupOrder(groupOrder++))
				.CreateGroup(CompanionSkillsGroup, g => _companionSkillsGroupBuilder = g.SetGroupOrder(groupOrder++))

				.CreateGroup(TroopGroup, g =>
				{
					var order = 0;
					g.SetGroupOrder(groupOrder++);
					AddFloat(g, nameof(TroopXPModifier), "{=adjlvl_name_TroopXPModifier}Troop XP Multiplier", 0.01f, 100f, () => TroopXPModifier, v => TroopXPModifier = v, order++,
						"{=adjlvl_hint_TroopXPModifier}Multiplies the XP regular troops gain toward their next upgrade. The XP numbers in the party screen still show the unmodified requirement. [Default: 1.00]");
				})

				.CreateGroup(SmithingGroup, g =>
				{
					var order = 0;
					g.SetGroupOrder(groupOrder++);
					AddFloat(g, nameof(SmithingResearchModifier), "{=adjlvl_name_PartResearch}Part Research Multiplier", 0.01f, 100f, () => SmithingResearchModifier, v => SmithingResearchModifier = v, order++,
						"{=adjlvl_hint_PartResearch}Multiplies the research points gained toward unlocking smithing parts, from smithing and from smelting. [Default: 1.00]");
					AddFloat(g, nameof(SmithingFreeBuildResearchModifier), "{=adjlvl_name_FreeBuildPartResearch}Free Build Part Research Multiplier", 0f, 100f, () => SmithingFreeBuildResearchModifier, v => SmithingFreeBuildResearchModifier = v, order++,
						"{=adjlvl_hint_FreeBuildPartResearch}Additional multiplier for the research points gained when a weapon is forged in free build mode. [Default: 1.00]");
				})

				.CreateGroup(OtherGroup, g =>
				{
					var order = 0;
					g.SetGroupOrder(groupOrder++);
					AddBool(g, nameof(EnableLogging), "{=adjlvl_name_EnableLogging}Enable Logging", () => EnableLogging, v => EnableLogging = v, order++,
						"{=adjlvl_hint_EnableLogging}Writes detail about every XP change to Documents\\Mount and Blade II Bannerlord\\Configs\\ModLogs\\AdjustableLeveling.log. The file grows quickly, so switch this on only while looking into a problem. Errors are always logged. [Default: OFF]");
					g.AddButton(
						nameof(OpenLogFolderAction),
						"{=adjlvl_name_OpenLogFolder}Open Log Folder",
						new ProxyRef<Action>(() => OpenLogFolderAction, v => OpenLogFolderAction = v),
						"{=adjlvl_button_OpenLogFolder}Open",
						b => b
						.SetHintText("{=adjlvl_hint_OpenLogFolder}Opens the folder with the Adjustable Leveling log file in Explorer.")
						.SetOrder(order++));
					g.AddButton(
						nameof(ResetAllValuesAction),
						"{=adjlvl_name_ResetAll}Reset All Settings to Defaults",
						new ProxyRef<Action>(() => ResetAllValuesAction, v => ResetAllValuesAction = v),
						"{=adjlvl_button_ResetAll}Reset",
						b => b
						.SetHintText("{=adjlvl_hint_ResetAll}Sets every Adjustable Leveling setting back to its default, which is the value of the game or the loaded overhaul. Reopen the mod options to see the refreshed values.")
						.SetOrder(order++));
				});

			foreach (var skill in skills)
				AddSkill(skill.Id, skill.Name);
		}
		#endregion

		#region PUBLIC METHODS
		public void Build()
		{
			GlobalSettings = _settingsBuilder.BuildAsGlobal();
			PerCampaignSettings = _settingsBuilder.BuildAsPerCampaign();

			GlobalSettings.Register();
			EnsureSettingsFileExists(GlobalSettings);
			DebugTraceUtility.Enabled = EnableLogging;
		}

		public void OnGameStart()
		{
			GlobalSettings.Unregister();
			PerCampaignSettings.Register();
			EnsureSettingsFileExists(PerCampaignSettings);
			DebugTraceUtility.Enabled = EnableLogging;
		}

		public void OnNewGameCreated()
		{
			// MCM drops the per-campaign settings between OnGameStart and here for a new game, so register again.
			PerCampaignSettings.Register();
			EnsureSettingsFileExists(PerCampaignSettings);
			DebugTraceUtility.Enabled = EnableLogging;
		}

		public void OnGameLoaded()
		{
			DebugTraceUtility.Enabled = EnableLogging;
		}

		public void OnGameEnd()
		{
			PerCampaignSettings.Unregister();
			GlobalSettings.Register();
			DebugTraceUtility.Enabled = EnableLogging;
		}

		public bool HasSkill(string id) => !string.IsNullOrWhiteSpace(id) && _skillIds.Contains(id);

		/// <summary>The user-type multiplier times the multiplier of that skill for that user type.</summary>
		public float GetSkillModifier(SkillObject skill, Hero hero)
		{
			var user = GetSkillUser(hero);
			float userModifier;
			string tag;
			switch (user)
			{
				case SkillUserEnum.Player:
					userModifier = PlayerSkillXPModifier;
					tag = PlayerTag;
					break;
				case SkillUserEnum.Clan:
					userModifier = ClanSkillXPModifier;
					tag = ClanTag;
					break;
				case SkillUserEnum.Companion:
					userModifier = CompanionSkillXPModifier;
					tag = CompanionTag;
					break;
				default:
					userModifier = NPCSkillXPModifier;
					tag = NPCTag;
					break;
			}

			// A skill without sliders (one of an overhaul that was not seen before) only gets the user-type multiplier.
			var skillModifier = 1f;
			var id = skill?.StringId;
			if (id != null && SkillXPModifiers.TryGetValue(tag + id, out var value))
				skillModifier = value;

			return userModifier * skillModifier;
		}

		public static SkillUserEnum GetSkillUser(Hero hero)
		{
			if (hero != null)
			{
				if (hero.CharacterObject?.IsPlayerCharacter == true)
					return SkillUserEnum.Player;
				if (hero.CompanionOf != null)
					return SkillUserEnum.Companion;
				if (Clan.PlayerClan != null && hero.Clan == Clan.PlayerClan)
					return SkillUserEnum.Clan;
			}
			return SkillUserEnum.NPC;
		}
		#endregion

		#region PRIVATE METHODS
		private static void AddInt(ISettingsPropertyGroupBuilder group, string id, string name, int min, int max, Func<int> get, Action<int> set, int order, string hint)
		{
			group.AddInteger(id, name, min, max, new ProxyRef<int>(get, set), b => b
				.SetHintText(hint)
				.SetOrder(order)
				.AddValueFormat("0"));
		}

		private static void AddFloat(ISettingsPropertyGroupBuilder group, string id, string name, float min, float max, Func<float> get, Action<float> set, int order, string hint)
		{
			group.AddFloatingInteger(id, name, min, max, new ProxyRef<float>(get, set), b => b
				.SetHintText(hint)
				.SetOrder(order)
				.AddValueFormat("0.00"));
		}

		private static void AddBool(ISettingsPropertyGroupBuilder group, string id, string name, Func<bool> get, Action<bool> set, int order, string hint)
		{
			group.AddBool(id, name, new ProxyRef<bool>(get, set), b => b
				.SetHintText(hint)
				.SetOrder(order));
		}

		private void AddSkill(string id, string name)
		{
			if (string.IsNullOrWhiteSpace(id) || !_skillIds.Add(id))
				return;

			try
			{
				var order = _skillOrder++;
				AddSkillSlider(_playerSkillsGroupBuilder, "PlayerSkillXPModifier_" + id, PlayerTag + id, name, order, PlayerSkillHint);
				AddSkillSlider(_npcSkillsGroupBuilder, "NPCSkillXPModifier_" + id, NPCTag + id, name, order, NPCSkillHint);
				AddSkillSlider(_clanSkillsGroupBuilder, "ClanSkillXPModifier_" + id, ClanTag + id, name, order, ClanSkillHint);
				AddSkillSlider(_companionSkillsGroupBuilder, "CompanionSkillXPModifier_" + id, CompanionTag + id, name, order, CompanionSkillHint);
			}
			catch (Exception exc)
			{
				GeneralUtility.Error($"{nameof(MCMSettings)}.{nameof(AddSkill)}('{id}')", exc);
			}
		}

		private void AddSkillSlider(ISettingsPropertyGroupBuilder group, string settingId, string key, string name, int order, string hint)
		{
			SkillXPModifiers[key] = 1f;
			AddFloat(group, settingId, name, 0f, 100f,
				() => SkillXPModifiers.TryGetValue(key, out var value) ? value : 1f,
				v => SkillXPModifiers[key] = v,
				order, hint);
		}

		private void ShowResetAllConfirmation()
		{
			InformationManager.ShowInquiry(new InquiryData(
				new TextObject("{=adjlvl_inquiryTitle_ResetAll}Reset Settings").ToString(),
				new TextObject("{=adjlvl_inquiryText_ResetAll}Set all Adjustable Leveling settings back to their defaults?").ToString(),
				true,
				true,
				new TextObject("{=adjlvl_yes}Yes").ToString(),
				new TextObject("{=adjlvl_no}No").ToString(),
				ResetAllValuesToDefaults,
				() => { }));
		}

		private void ResetAllValuesToDefaults()
		{
			try
			{
				ApplyDefaults();

				// Both settings objects read and write the properties above, so they only need to be told to save.
				var provider = BaseSettingsProvider.Instance;
				if (provider != null)
				{
					Persist(provider, PerCampaignSettings);
					Persist(provider, GlobalSettings);
				}

				DebugTraceUtility.Enabled = EnableLogging;
				GeneralUtility.Info("reset-to-defaults: all settings reset.");
				InformationManager.DisplayMessage(new InformationMessage(
					new TextObject("{=adjlvl_text_ResetDone}Adjustable Leveling: settings reset to defaults. Reopen the mod options to see them.").ToString()));
			}
			catch (Exception exc)
			{
				GeneralUtility.Error(nameof(ResetAllValuesToDefaults), exc);
			}
		}

		private static void Persist(BaseSettingsProvider provider, BaseSettings settings)
		{
			if (settings == null)
				return;
			try
			{
				provider.OverrideSettings(settings);
				provider.SaveSettings(settings);
			}
			catch (Exception exc)
			{
				GeneralUtility.Info($"reset-to-defaults: could not save '{settings.GetType().Name}': {exc.GetType().Name}: {exc.Message}");
			}
		}

		private void OpenLogFolder()
		{
			try
			{
				var logDir = DebugTraceUtility.LogDirectoryPath;
				if (string.IsNullOrWhiteSpace(logDir))
					return;

				System.IO.Directory.CreateDirectory(logDir);
				Process.Start(new ProcessStartInfo
				{
					FileName = logDir,
					UseShellExecute = true
				});
			}
			catch (Exception exc)
			{
				GeneralUtility.Error(nameof(OpenLogFolder), exc);
			}
		}

		private void EnsureSettingsFileExists(BaseSettings settings)
		{
			try
			{
				var provider = BaseSettingsProvider.Instance;
				if (provider == null || settings == null)
					return;

				provider.SaveSettings(settings);
			}
			catch (Exception exc)
			{
				GeneralUtility.TraceOnce($"mcm-settings-create-failed:{settings?.GetType().Name}", $"{nameof(MCMSettings)}.{nameof(EnsureSettingsFileExists)}: unable to create settings file for '{settings?.GetType().Name}': {exc.GetType()}: {exc.Message}");
			}
		}
		#endregion
	}
}
