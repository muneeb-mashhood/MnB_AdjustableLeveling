using AdjustableLeveling.Leveling;
using AdjustableLeveling.Settings;
using AdjustableLeveling.Utility;
using System;
using System.Linq;
using System.Reflection;
using System.Text;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TaleWorlds.MountAndBlade;

namespace AdjustableLeveling.General
{
	public class AdjustableLeveling : MBSubModuleBase
	{
		private bool _isInitialized = false;
		private bool _shownLargeLogWarning = false;

		#region OVERRIDES
		protected override void OnSubModuleLoad()
		{
			base.OnSubModuleLoad();

			try
			{
				Patches.Apply();
			}
			catch (Exception exc)
			{
				GeneralUtility.Error(nameof(OnSubModuleLoad), exc);
			}
		}

		protected override void OnBeforeInitialModuleScreenSetAsRoot()
		{
			base.OnBeforeInitialModuleScreenSetAsRoot();

			try
			{
				if (_isInitialized)
					return;
				_isInitialized = true;

				var moduleNames = GetActiveModules();
				GameValues.SetModules(moduleNames);
				var skills = SkillCatalog.GetSkills(moduleNames);

				// Before the settings are read: bring the settings of 1.x and 2.0 over where this version has none yet.
				var carriedOver = SettingsMigration.Run(System.IO.Path.Combine(DebugTraceUtility.ConfigsPath, "ModSettings"));

				MCMSettings.Settings = new MCMSettings(skills);
				MCMSettings.Settings.Build();

				foreach (var line in carriedOver)
					GeneralUtility.Info($"settings: {line}");
				if (carriedOver.Any(SettingsMigration.IsCarriedOver))
					GeneralUtility.Message(new TextObject("{=adjlvl_text_SettingsCarriedOver}Adjustable Leveling: your settings from the previous version were carried over.").ToString());

				GeneralUtility.Info($"start: version {typeof(AdjustableLeveling).Assembly.GetName().Version}, {skills.Count} skills with sliders, modules: {string.Join(", ", moduleNames)}");
			}
			catch (Exception exc)
			{
				GeneralUtility.Error(nameof(OnBeforeInitialModuleScreenSetAsRoot), exc);
			}
		}

		protected override void OnGameStart(Game game, IGameStarter gameStarterObject)
		{
			base.OnGameStart(game, gameStarterObject);

			try
			{
				ShowLargeLogWarningIfNeeded();

				if (game.GameType is Campaign && gameStarterObject is CampaignGameStarter starter)
				{
					MCMSettings.Settings?.OnGameStart();

					// Added on top of the models of the modules loaded before this one; the model reaches
					// the previous one through BaseModel.
					starter.AddModel<CharacterDevelopmentModel>(new AdjustableCharacterDevelopmentModel());
				}
			}
			catch (Exception exc)
			{
				GeneralUtility.Error(nameof(OnGameStart), exc);
			}
		}

		public override void OnNewGameCreated(Game game, object initializerObject)
		{
			base.OnNewGameCreated(game, initializerObject);

			try
			{
				if (game.GameType is Campaign)
				{
					MCMSettings.Settings?.OnNewGameCreated();
					GameCreatedOrLoaded(game);
				}
			}
			catch (Exception exc)
			{
				GeneralUtility.Error(nameof(OnNewGameCreated), exc);
			}
		}

		public override void OnGameLoaded(Game game, object initializerObject)
		{
			base.OnGameLoaded(game, initializerObject);

			try
			{
				if (game.GameType is Campaign)
				{
					MCMSettings.Settings?.OnGameLoaded();
					GameCreatedOrLoaded(game);
				}
			}
			catch (Exception exc)
			{
				GeneralUtility.Error(nameof(OnGameLoaded), exc);
			}
		}

		public override void OnGameEnd(Game game)
		{
			base.OnGameEnd(game);

			try
			{
				if (game.GameType is Campaign)
					MCMSettings.Settings?.OnGameEnd();
			}
			catch (Exception exc)
			{
				GeneralUtility.Error(nameof(OnGameEnd), exc);
			}
		}
		#endregion

		#region PRIVATE METHODS
		private static string[] GetActiveModules()
		{
			try
			{
				return Utilities.GetModulesNames() ?? new string[0];
			}
			catch (Exception exc)
			{
				GeneralUtility.Info($"start: could not read the active module list: {exc.Message}");
				return new string[0];
			}
		}

		private void GameCreatedOrLoaded(Game game)
		{
			CheckActiveModel();
			Patches.PatchActiveSmithingModel();
			ReportSkillsWithoutSliders();
			FixHeroXpOutOfBounds(game);
			LogLevelOverview();
		}

		/// <summary>Writes the XP needed for the first levels and where the player stands, to compare with the settings.</summary>
		private static void LogLevelOverview()
		{
			try
			{
				var model = Campaign.Current?.Models?.CharacterDevelopmentModel;
				if (model == null)
					return;

				var unreachable = model.GetMaxSkillPoint();
				var table = new StringBuilder();
				foreach (var level in new[] { 2, 3, 4, 5, 10, 20, 30, 40, 50, 62 })
				{
					var xp = model.SkillsRequiredForLevel(level);
					table.Append(xp >= unreachable ? $" L{level}=unreachable" : $" L{level}={xp:N0}");
				}
				GeneralUtility.Info($"levels: total XP needed:{table}");

				var hero = Hero.MainHero;
				if (hero != null)
					GeneralUtility.Info($"levels: player '{hero.Name}': {Patches.DescribeLevel(hero)}");
			}
			catch (Exception exc)
			{
				GeneralUtility.Info($"levels: overview failed: {exc.Message}");
			}
		}

		private static void CheckActiveModel()
		{
			var active = Campaign.Current?.Models?.CharacterDevelopmentModel;
			if (active is AdjustableCharacterDevelopmentModel mine)
			{
				GeneralUtility.Info($"model: active, building on '{mine.Inner.GetType().FullName}'.");
				return;
			}

			// Another mod's model was added after this one, so the level, attribute, focus and learning
			// settings never get asked. The XP multipliers still work.
			var text = new TextObject("{=adjlvl_text_ModelNotActive}Adjustable Leveling: '{MODEL}' is loaded after this mod, so the level, attribute, focus and learning settings have no effect. Move Adjustable Leveling below that mod in the load order.");
			text.SetTextVariable("MODEL", active?.GetType().Name ?? "?");
			GeneralUtility.Message(text.ToString(), Colors.Yellow);
		}

		private static void ReportSkillsWithoutSliders()
		{
			var settings = MCMSettings.Settings;
			if (settings == null)
				return;

			var missing = SkillCatalog.RecordCampaignSkills(settings.HasSkill);
			if (missing.Count == 0)
				return;

			var text = new TextObject("{=adjlvl_text_NewSkills}Adjustable Leveling: found {COUNT} skill(s) without their own XP sliders ({SKILLS}). They get sliders after the game is restarted.");
			text.SetTextVariable("COUNT", missing.Count);
			text.SetTextVariable("SKILLS", string.Join(", ", missing.Select(s => s.Name)));
			GeneralUtility.Message(text.ToString());
		}

		/// <summary>
		/// A hero keeps its level when the level curve changes. If its total XP no longer lies between the
		/// requirement of its level and that of the next one, it is put halfway between the two.
		/// </summary>
		internal static void FixHeroXpOutOfBounds(Game game)
		{
			var model = Campaign.Current?.Models?.CharacterDevelopmentModel;
			var totalXpField = typeof(HeroDeveloper).GetField("_totalXp", BindingFlags.NonPublic | BindingFlags.Instance);
			if (model == null || totalXpField == null)
				return;

			var unreachable = model.GetMaxSkillPoint();
			var checkedHeroes = 0;
			var adjustedHeroes = 0;
			var examples = new StringBuilder();
			foreach (var character in game.ObjectManager.GetObjectTypeList<CharacterObject>())
			{
				if (!character.IsHero || !(character.HeroObject is Hero hero) || !(hero.HeroDeveloper is HeroDeveloper developer))
					continue;

				checkedHeroes++;
				var level = hero.Level;
				if (level <= 0)
					continue;

				var totalXp = developer.TotalXp;
				var currentXp = model.SkillsRequiredForLevel(level);
				var nextXp = model.SkillsRequiredForLevel(level + 1);

				// A level above the highest reachable one has no XP range to fit into; leave such heroes alone.
				if (currentXp >= unreachable)
					continue;

				var nextReachable = nextXp < unreachable;
				if (totalXp >= currentXp && (!nextReachable || totalXp <= nextXp))
					continue;

				var newTotalXp = nextReachable ? currentXp + (nextXp - currentXp) / 2 : currentXp;
				totalXpField.SetValue(developer, newTotalXp);
				adjustedHeroes++;
				if (adjustedHeroes <= 5)
					examples.Append($" [{hero.StringId} lvl={level} xp={totalXp}->{newTotalXp}]");
			}

			GeneralUtility.Info($"heroes: checked={checkedHeroes}, xp adjusted to fit level={adjustedHeroes}.{examples}");
		}

		private void ShowLargeLogWarningIfNeeded()
		{
			if (_shownLargeLogWarning)
				return;

			try
			{
				const long thresholdBytes = 100L * 1024L * 1024L;
				var (totalBytes, fileCount) = DebugTraceUtility.GetCombinedLogSize();
				if (fileCount <= 0 || totalBytes <= thresholdBytes)
					return;

				var text = new TextObject("{=adjlvl_inquiryText_LargeLog}The Adjustable Leveling log has grown to {SIZE} MB.\n\nLocation: {PATH}\n\nSwitch logging off in the mod options when you are not looking into a problem, and delete the old log file.");
				text.SetTextVariable("SIZE", (totalBytes / (1024f * 1024f)).ToString("0"));
				text.SetTextVariable("PATH", DebugTraceUtility.LogDirectoryPath ?? "?");

				InformationManager.ShowInquiry(new InquiryData(
					new TextObject("{=adjlvl_inquiryTitle_LargeLog}Adjustable Leveling: Large Log File").ToString(),
					text.ToString(),
					true,
					false,
					new TextObject("{=adjlvl_ok}OK").ToString(),
					string.Empty,
					() => { },
					() => { }));

				_shownLargeLogWarning = true;
			}
			catch (Exception exc)
			{
				GeneralUtility.Error(nameof(ShowLargeLogWarningIfNeeded), exc);
			}
		}
		#endregion
	}
}
