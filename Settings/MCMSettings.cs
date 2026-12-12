using AdjustableLeveling.Utility;
using MCM.Abstractions;
using MCM.Abstractions.Base;
using MCM.Abstractions.Base.Global;
using MCM.Abstractions.Base.PerCampaign;
using MCM.Abstractions.FluentBuilder;
using MCM.Common;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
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
	/// The settings screen of Adjustable Leveling 1.x. XP settings are modifiers (1.00 = unchanged). Level,
	/// attribute, focus and learning limit settings are plain numbers that are applied as they are set; their
	/// defaults are the base game's values (see <see cref="GameValues"/>).
	/// </summary>
	public class MCMSettings
	{
		#region CONSTANTS
		// "_v3": the numbers of 2.0 had another meaning (0 = game value, learning limit multipliers), and
		// those of 1.x another again, so neither file must be picked up by this version.
		public const string Id = "AdjustableLeveling_v3";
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
		private const string SmithingGroup = "{=adjlvl_group_SmithingResearch}Smithing Research";
		private const string OtherGroup = "{=adjlvl_group_Other}Other";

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
		public bool UseFasterLevelingCurve { get; set; }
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
		public int LearningLimitIncreasePerAttributePoint { get; set; }
		public int LearningLimitIncreasePerFocusPoint { get; set; }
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
			UseFasterLevelingCurve = false;
			UseCustomLevelCurve = false;
			CustomCurveBase = 25;
			CustomCurveExponent = 3f;
			LevelXPModifier = 1f;

			// The base game's values.
			foreach (var key in GameValues.Keys)
				SetNumber(key, GameValues.Get(key));

			LearningLimitIncreasePerAttributePoint = GameValues.LearningLimitPerAttributePoint;
			LearningLimitIncreasePerFocusPoint = GameValues.LearningLimitPerFocusPoint;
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
			ResetAllValuesAction = ResetFromDefaultsJson;

			var groupOrder = 0;
			_settingsBuilder = BaseSettingsBuilder.Create(Id, DisplayName)
				.SetFormat(FormatType)
				.SetFolderName(FolderName)
				.SetSubFolder(string.Empty)

				.CreateGroup(CharacterGroup, g =>
				{
					var order = 0;
					g.SetGroupOrder(groupOrder++);
					g.AddBool(nameof(UseFasterLevelingCurve), "{=adjlvl_name_FasterLevelingCurve}Faster Leveling Curve", new ProxyRef<bool>(() => UseFasterLevelingCurve, v => UseFasterLevelingCurve = v), b => b
						.SetHintText("{=adjlvl_hint_FasterLevelingCurve}OFF: levels need the XP the game asks for. ON: the faster curve of Adjustable Leveling 1.x is used (500 x Level ^ 2 for each next level, 40.7m XP in total for level 62). WARNING: make a backup save first. When this is changed in a running campaign, heroes keep their level, and a hero whose XP does not fit that level any more restarts halfway to the next level. [Default: OFF]")
						.SetRequireRestart(false)
						.SetOrder(order++));
					AddInt(g, nameof(MaxCharacterLevel), "{=adjlvl_name_MaxCharacterLevel}Maximum Character Level", 1, 1024, () => MaxCharacterLevel, v => MaxCharacterLevel = v, order++,
						"{=adjlvl_hint_MaxCharacterLevel}Adjust the maximum achievable character level. The game stores XP as a whole number of at most about 2.1 billion, and the game's own curve already needs most of that for level 62, so higher levels are only reachable with the faster or the custom level curve. [Default: 62]");
					AddFloat(g, nameof(LevelXPModifier), "{=adjlvl_name_CharacterLevelXPModifier}Character Level XP Modifier", 0.01f, 100f, () => LevelXPModifier, v => LevelXPModifier = v, order++,
						"{=adjlvl_hint_CharacterLevelXPModifier}Adjust how skill xp is converted into level xp, default is 1-to-1 at 1.00. [Default: 1.00]");

					AddInt(g, nameof(LevelsPerAttributePoint), "{=adjlvl_name_LevelsPerAttributePoint}Levels per Attribute Point", 1, 100, () => LevelsPerAttributePoint, v => LevelsPerAttributePoint = v, order++,
						"{=adjlvl_hint_LevelsPerAttributePoint}Number of level ups required to gain an attribute point. Only affects future level ups, so it should be changed before starting a new campaign to take full effect! [Default: 4]");
					AddInt(g, nameof(FocusPointsPerLevel), "{=adjlvl_name_FocusPointsPerLevel}Focus Points per Level", 1, 100, () => FocusPointsPerLevel, v => FocusPointsPerLevel = v, order++,
						"{=adjlvl_hint_FocusPointsPerLevel}Focus points gained per level. [Default: 1]");
					AddInt(g, nameof(MaxAttribute), "{=adjlvl_name_MaxAttributePointsForAttribute}Max Attribute Points for Attribute", 1, 1000, () => MaxAttribute, v => MaxAttribute = v, order++,
						"{=adjlvl_hint_MaxAttributePointsForAttribute}Attribute point limit per attribute. [Default: 10]");
					AddInt(g, nameof(MaxFocusPerSkill), "{=adjlvl_name_MaxFocusPointsForSkill}Max Focus Points for Skill", 1, 1000, () => MaxFocusPerSkill, v => MaxFocusPerSkill = v, order++,
						"{=adjlvl_hint_MaxFocusPointsForSkill}Focus point limit per skill. (UI will at most show 5 points) [Default: 5]");
					AddInt(g, nameof(AttributePointsAtStart), "{=adjlvl_name_AttributePointsAtStart}Attribute Points at Start", 1, 1000, () => AttributePointsAtStart, v => AttributePointsAtStart = v, order++,
						"{=adjlvl_hint_AttributePointsAtStart}Attribute points a newly created hero starts with. This applies to NPCs, not to the player's character creation. [Default: 15]");
					AddInt(g, nameof(FocusPointsAtStart), "{=adjlvl_name_FocusPointsAtStart}Focus Points at Start", 1, 1000, () => FocusPointsAtStart, v => FocusPointsAtStart = v, order++,
						"{=adjlvl_hint_FocusPointsAtStart}Focus points a newly created hero starts with. This applies to NPCs, not to the player's character creation. [Default: 5, or 11 with War Sails]");

					AddBool(g, nameof(UseCustomLevelCurve), "{=adjlvl_name_CustomLevelCurve}Use Custom Level Curve", () => UseCustomLevelCurve, v => UseCustomLevelCurve = v, order++,
						"{=adjlvl_hint_CustomLevelCurve}ON: the XP for each next level is Base x Level ^ Exponent, set below; this replaces the game's curve and the faster curve. WARNING: make a backup save first. When this is changed in a running campaign, heroes keep their level, and a hero whose XP does not fit that level any more restarts halfway to the next level. [Default: OFF]");
					AddInt(g, nameof(CustomCurveBase), "{=adjlvl_name_CustomCurveBase}Custom Curve: Base", 1, 100000, () => CustomCurveBase, v => CustomCurveBase = v, order++,
						"{=adjlvl_hint_CustomCurveBase}Only used with the custom level curve. XP needed to go from level N-1 to level N is Base x N ^ Exponent. 25 with exponent 3 needs 95 million XP in total for level 62; 500 with exponent 2 needs 41 million. [Default: 25]");
					AddFloat(g, nameof(CustomCurveExponent), "{=adjlvl_name_CustomCurveExponent}Custom Curve: Exponent", 0f, 6f, () => CustomCurveExponent, v => CustomCurveExponent = v, order++,
						"{=adjlvl_hint_CustomCurveExponent}Only used with the custom level curve. Higher values make late levels much more expensive than early ones; 0 makes every level cost the same. Levels whose total XP would pass about 2.1 billion cannot be reached. [Default: 3.00]");
				})

				.CreateGroup(SkillGroup, g =>
				{
					var order = 0;
					g.SetGroupOrder(groupOrder++);
					AddInt(g, nameof(LearningLimitIncreasePerAttributePoint), "{=adjlvl_name_LearningLimitAttributePoint}Learning Limit Increase per Attribute Point", 0, 1000, () => LearningLimitIncreasePerAttributePoint, v => LearningLimitIncreasePerAttributePoint = v, order++,
						"{=adjlvl_hint_LearningLimitAttributePoint}E.g. at 10 and with 10 AP an additional 100 skill points can be gained at reducing learning rate. [Default: 10]");
					AddInt(g, nameof(LearningLimitIncreasePerFocusPoint), "{=adjlvl_name_LearningLimitFocusPoint}Learning Limit Increase per Focus Point", 0, 1000, () => LearningLimitIncreasePerFocusPoint, v => LearningLimitIncreasePerFocusPoint = v, order++,
						"{=adjlvl_hint_LearningLimitFocusPoint}Adjust the learning limit increase per focus point. [Default: 30]");
					AddInt(g, nameof(BaseLearningLimit), "{=adjlvl_name_BaseLearningLimit}Base Learning Limit", 0, 1000, () => BaseLearningLimit, v => BaseLearningLimit = v, order++,
						"{=adjlvl_hint_BaseLearningLimit}The base learning limit achievable without focus points. [Default: 0]");

					AddFloat(g, nameof(MinLearningRate), "{=adjlvl_name_MinLearningRate}Minimum Learning Rate", 0f, 100f, () => MinLearningRate, v => MinLearningRate = v, order++,
						"{=adjlvl_hint_MinLearningRate}Set a minimum learning rate, so that no learning limit exists. [Default: 0.00]");
					AddFloat(g, nameof(MaxLearningRate), "{=adjlvl_name_MaxLearningRate}Maximum Learning Rate", 0f, 100f, () => MaxLearningRate, v => MaxLearningRate = v, order++,
						"{=adjlvl_hint_MaxLearningRate}Set a maximum learning rate, zero disables it. [Default: 0.00]");

					AddFloat(g, nameof(PlayerSkillXPModifier), "{=adjlvl_name_PlayerSkillXPModifier}Player Skill XP Modifier", 0f, 100f, () => PlayerSkillXPModifier, v => PlayerSkillXPModifier = v, order++,
						"{=adjlvl_hint_PlayerSkillXPModifier}Sets the skill learning rate for the player character. [Default: 1.00]");
					AddFloat(g, nameof(NPCSkillXPModifier), "{=adjlvl_name_NPCSkillXPModifier}NPC Skill XP Modifier", 0f, 100f, () => NPCSkillXPModifier, v => NPCSkillXPModifier = v, order++,
						"{=adjlvl_hint_NPCSkillXPModifier}Sets the skill learning rate for all NPCs, except clan members and companions. [Default: 1.00]");
					AddFloat(g, nameof(ClanSkillXPModifier), "{=adjlvl_name_ClanSkillXPModifier}Clan Skill XP Modifier", 0f, 100f, () => ClanSkillXPModifier, v => ClanSkillXPModifier = v, order++,
						"{=adjlvl_hint_ClanSkillXPModifier}Sets the skill learning rate for clan members. [Default: 1.00]");
					AddFloat(g, nameof(CompanionSkillXPModifier), "{=adjlvl_name_CompanionSkillXPModifier}Companion Skill XP Modifier", 0f, 100f, () => CompanionSkillXPModifier, v => CompanionSkillXPModifier = v, order++,
						"{=adjlvl_hint_CompanionSkillXPModifier}Sets the skill learning rate for companions. [Default: 1.00]");

					AddBool(g, nameof(UseSmoothLearningRate), "{=adjlvl_name_SmoothLearningRate}Use Smooth Learning Rate", () => UseSmoothLearningRate, v => UseSmoothLearningRate = v, order++,
						"{=adjlvl_hint_SmoothLearningRate}OFF: the learning rate of the game (or the loaded overhaul) is used. ON: the learning rate of Adjustable Leveling 1.x is used instead. It starts high and falls steadily as the skill approaches its learning limit, instead of staying constant and then dropping to zero. [Default: OFF]");
				})

				// One slider per skill in each of these; they are filled by AddSkill below.
				.CreateGroup(PlayerSkillsGroup, g => _playerSkillsGroupBuilder = g.SetGroupOrder(groupOrder++))
				.CreateGroup(NPCSkillsGroup, g => _npcSkillsGroupBuilder = g.SetGroupOrder(groupOrder++))
				.CreateGroup(ClanSkillsGroup, g => _clanSkillsGroupBuilder = g.SetGroupOrder(groupOrder++))
				.CreateGroup(CompanionSkillsGroup, g => _companionSkillsGroupBuilder = g.SetGroupOrder(groupOrder++))

				.CreateGroup(OtherGroup, g =>
				{
					var order = 0;
					g.SetGroupOrder(groupOrder++);
					AddFloat(g, nameof(TroopXPModifier), "{=adjlvl_name_TroopXPModifier}Troop XP Modifier", 0.01f, 100f, () => TroopXPModifier, v => TroopXPModifier = v, order++,
						"{=adjlvl_hint_TroopXPModifier}Modifies XP gained for upgrading troops. (Required XP numbers in roster will show unmodified values.) [Default: 1.00]");
					AddBool(g, nameof(EnableLogging), "{=adjlvl_name_EnableLogging}Enable Logging", () => EnableLogging, v => EnableLogging = v, order++,
						"{=adjlvl_hint_EnableLogging}Writes detail about every XP change to Documents\\Mount and Blade II Bannerlord\\Configs\\ModLogs\\AdjustableLeveling.log. The file grows quickly, so switch this on only while looking into a problem. Errors are always logged. [Default: OFF]");
					g.AddButton(
						nameof(OpenLogFolderAction),
						"{=adjlvl_name_OpenLogFolder}Open Log Folder",
						new ProxyRef<Action>(() => OpenLogFolderAction, v => OpenLogFolderAction = v),
						"{=adjlvl_button_OpenLogFolder}Open Log Folder",
						b => b
						.SetHintText("{=adjlvl_hint_OpenLogFolder}Opens the Adjustable Leveling log folder in Explorer.")
						.SetOrder(order++));
					g.AddButton(
						nameof(ResetAllValuesAction),
						"{=adjlvl_name_ResetFromJson}Reset settings from defaults JSON",
						new ProxyRef<Action>(() => ResetAllValuesAction, v => ResetAllValuesAction = v),
						"{=adjlvl_button_ResetFromJson}Reset from JSON",
						b => b
						.SetHintText("{=adjlvl_hint_ResetFromJson}Loads values from ModuleData/adjustableleveling.defaults.json and applies them. Reopen MCM to view refreshed values.")
						.SetOrder(order++));
				})

				.CreateGroup(SmithingGroup, g =>
				{
					var order = 0;
					g.SetGroupOrder(groupOrder++);
					AddFloat(g, nameof(SmithingResearchModifier), "{=adjlvl_name_PartResearch}Part Research Modifier", 0.01f, 100f, () => SmithingResearchModifier, v => SmithingResearchModifier = v, order++,
						"{=adjlvl_hint_PartResearch}Adjust smithing part research gain rate for smithing and smelting weapons. [Default: 1.00]");
					AddFloat(g, nameof(SmithingFreeBuildResearchModifier), "{=adjlvl_name_FreeBuildPartResearch}Free Build Part Research Modifier", 0f, 100f, () => SmithingFreeBuildResearchModifier, v => SmithingFreeBuildResearchModifier = v, order++,
						"{=adjlvl_hint_FreeBuildPartResearch}Adjust smithing part research gain rate when in free build mode, on top of what the game gives there. [Default: 1.00]");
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

		/// <summary>A plain-number setting by its name in <see cref="GameValues"/>.</summary>
		public int Number(string key)
		{
			switch (key)
			{
				case GameValues.MaxCharacterLevel: return MaxCharacterLevel;
				case GameValues.LevelsPerAttributePoint: return LevelsPerAttributePoint;
				case GameValues.FocusPointsPerLevel: return FocusPointsPerLevel;
				case GameValues.MaxAttribute: return MaxAttribute;
				case GameValues.MaxFocusPerSkill: return MaxFocusPerSkill;
				case GameValues.AttributePointsAtStart: return AttributePointsAtStart;
				case GameValues.FocusPointsAtStart: return FocusPointsAtStart;
				default: return 0;
			}
		}

		public void SetNumber(string key, int value)
		{
			switch (key)
			{
				case GameValues.MaxCharacterLevel: MaxCharacterLevel = value; break;
				case GameValues.LevelsPerAttributePoint: LevelsPerAttributePoint = value; break;
				case GameValues.FocusPointsPerLevel: FocusPointsPerLevel = value; break;
				case GameValues.MaxAttribute: MaxAttribute = value; break;
				case GameValues.MaxFocusPerSkill: MaxFocusPerSkill = value; break;
				case GameValues.AttributePointsAtStart: AttributePointsAtStart = value; break;
				case GameValues.FocusPointsAtStart: FocusPointsAtStart = value; break;
			}
		}

		/// <summary>The setting to apply instead of the game's value (0 only if the setting is not a positive number).</summary>
		public int Changed(string key)
		{
			var value = Number(key);
			return value > 0 ? value : 0;
		}

		/// <summary>Writes the current values to both settings files (this campaign's and the one for new campaigns).</summary>
		public void SaveAll()
		{
			var provider = BaseSettingsProvider.Instance;
			if (provider == null)
				return;
			Persist(provider, PerCampaignSettings);
			Persist(provider, GlobalSettings);
		}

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

		private const string DefaultsFileName = "adjustableleveling.defaults.json";

		private static IEnumerable<PropertyInfo> ValueProperties =>
			typeof(MCMSettings)
				.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
				.Where(p => p.CanRead && p.CanWrite && (p.PropertyType == typeof(int) || p.PropertyType == typeof(float) || p.PropertyType == typeof(bool)));

		/// <summary>
		/// The "Reset from JSON" button. The defaults file lists every value setting by name; a value missing
		/// from it falls back to the built-in default, and the file is created when it does not exist.
		/// Per-skill modifiers go back to 1.00 unless the file lists them under "SkillXPModifiers".
		/// </summary>
		private void ResetFromDefaultsJson()
		{
			try
			{
				var assemblyDir = System.IO.Path.GetDirectoryName(typeof(MCMSettings).Assembly.Location) ?? "";
				var path = System.IO.Path.GetFullPath(System.IO.Path.Combine(assemblyDir, "..", "..", "ModuleData", DefaultsFileName));
				JObject file = null;
				var source = "built-in defaults";

				ApplyDefaults();
				if (System.IO.File.Exists(path))
				{
					try
					{
						file = JObject.Parse(System.IO.File.ReadAllText(path));
						source = path;
					}
					catch (Exception exc)
					{
						GeneralUtility.Info($"reset-from-json: '{path}' could not be read, built-in defaults are used: {exc.Message}");
					}
				}
				else
				{
					try
					{
						var root = new JObject();
						foreach (var property in ValueProperties)
							root[property.Name] = JToken.FromObject(property.GetValue(this));
						System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
						System.IO.File.WriteAllText(path, root.ToString(Newtonsoft.Json.Formatting.Indented));
					}
					catch
					{
						// The module folder may be read-only; the built-in defaults are applied either way.
					}
				}

				if (file != null)
				{
					foreach (var property in ValueProperties)
					{
						var token = file.GetValue(property.Name, StringComparison.OrdinalIgnoreCase) as JValue;
						if (token == null || token.Type == JTokenType.Null)
							continue;
						try
						{
							property.SetValue(this, Convert.ChangeType(token.Value, property.PropertyType, System.Globalization.CultureInfo.InvariantCulture));
						}
						catch (Exception exc)
						{
							GeneralUtility.Info($"reset-from-json: value of '{property.Name}' in '{path}' is invalid, built-in default is used: {exc.Message}");
						}
					}

					if (file.GetValue(nameof(SkillXPModifiers), StringComparison.OrdinalIgnoreCase) is JObject skillValues)
					{
						foreach (var entry in skillValues.Properties())
						{
							if (SkillXPModifiers.ContainsKey(entry.Name) && entry.Value is JValue value && value.Type != JTokenType.Null)
								SkillXPModifiers[entry.Name] = Convert.ToSingle(value.Value, System.Globalization.CultureInfo.InvariantCulture);
						}
					}
				}

				// Both settings objects read and write the properties above, so they only need to be told to save.
				SaveAll();

				DebugTraceUtility.Enabled = EnableLogging;
				GeneralUtility.Info($"reset-from-json: settings set from {source}.");
				InformationManager.DisplayMessage(new InformationMessage(
					new TextObject("{=adjlvl_text_ResetDone}Adjustable Leveling: settings reset from defaults JSON. Reopen MCM to view refreshed values.").ToString()));
			}
			catch (Exception exc)
			{
				GeneralUtility.Error(nameof(ResetFromDefaultsJson), exc);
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
				GeneralUtility.Info($"settings: could not save '{settings.GetType().Name}': {exc.GetType().Name}: {exc.Message}");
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
