using AdjustableLeveling.Leveling;
using AdjustableLeveling.Settings;
using AdjustableLeveling.Utility;
using HarmonyLib;
using System;
using System.Linq;
using System.Reflection;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using System.Text;

namespace AdjustableLeveling.General;

public class AdjustableLeveling : MBSubModuleBase
{
	#region PROPERTIES
	private static CharacterDevelopmentModel _characterDevelopmentModel;
	public static CharacterDevelopmentModel CharacterDevelopmentModel =>
		_characterDevelopmentModel;
	#endregion

	#region FIELDS
	private bool _isInitialized = false;
	private bool _shownLargeLogWarning = false;

	private Func<CharacterDevelopmentModel> _cdmInitializer = null;
	#endregion

	#region OVERRIDES
	protected override void OnSubModuleLoad()
	{
		base.OnSubModuleLoad();
		GeneralUtility.Trace($"{nameof(AdjustableLeveling)}.{nameof(OnSubModuleLoad)}: begin");

		try
		{
			var harmony = new Harmony("sy.adjustableleveling");
			harmony.PatchAll(Assembly.GetExecutingAssembly());
			GeneralUtility.Trace($"{nameof(AdjustableLeveling)}.{nameof(OnSubModuleLoad)}: Harmony patches applied");
		}
		catch (Exception exc)
		{
			GeneralUtility.Message($"ERROR: Adjustable Leveling failed at ({nameof(OnSubModuleLoad)}):\n{exc.GetType()}: {exc.Message}\n{exc.StackTrace}");
		}
	}

	protected override void OnBeforeInitialModuleScreenSetAsRoot()
	{
		base.OnBeforeInitialModuleScreenSetAsRoot();
		GeneralUtility.Trace($"{nameof(AdjustableLeveling)}.{nameof(OnBeforeInitialModuleScreenSetAsRoot)}: begin");

		try
		{
			if (_isInitialized)
				return;
			_isInitialized = true;

			MCMSettings.Settings = new MCMSettings();

			var moduleNames = Utilities.GetModulesNames();
			GeneralUtility.Trace($"{nameof(AdjustableLeveling)}: loaded modules: {string.Join(", ", moduleNames)}");
			CheckCompatibilityRequired(moduleNames, "TOR_Core", TORUtility.InitializeCompatibility);

			MCMSettings.Settings.Build();
			GeneralUtility.Trace($"{nameof(AdjustableLeveling)}.{nameof(OnBeforeInitialModuleScreenSetAsRoot)}: settings built");

			if (!TaleWorlds.MountAndBlade.Module.CurrentModule.StartupInfo.IsContinueGame)
				MCMSettings.Settings.AttentionWindow(false);
		}
		catch (Exception exc)
		{
			GeneralUtility.Message($"ERROR: Adjustable Leveling failed at ({nameof(OnBeforeInitialModuleScreenSetAsRoot)}): {exc.GetType()}: {exc.Message}\n{exc.StackTrace}");
		}
	}

	protected override void OnGameStart(Game game, IGameStarter gameStarterObject)
	{
		base.OnGameStart(game, gameStarterObject);
		GeneralUtility.Trace($"{nameof(AdjustableLeveling)}.{nameof(OnGameStart)}: gameType={game?.GameType?.GetType().Name}");

		try
		{
			ShowLargeLogWarningIfNeeded();

			if (game.GameType is Campaign)
			{
				//GeneralUtility.Message("OnGameStart", false, Colors.Magenta);
				MCMSettings.Settings.OnGameStart();

				_characterDevelopmentModel = _cdmInitializer?.Invoke() ?? new AdjustableCharacterDevelopmentModel();
				((CampaignGameStarter)gameStarterObject).AddModel(CharacterDevelopmentModel);
				GeneralUtility.Trace($"{nameof(AdjustableLeveling)}.{nameof(OnGameStart)}: registered model={CharacterDevelopmentModel?.GetType().FullName}");
			}
		}
		catch (Exception exc)
		{
			GeneralUtility.Message($"ERROR: Adjustable Leveling failed at ({nameof(OnGameStart)}): {exc.GetType()}: {exc.Message}\n{exc.StackTrace}");
		}
	}

	public override void OnNewGameCreated(Game game, object initializerObject)
	{
		base.OnNewGameCreated(game, initializerObject);
		GeneralUtility.Trace($"{nameof(AdjustableLeveling)}.{nameof(OnNewGameCreated)}: gameType={game?.GameType?.GetType().Name}");

		try
		{
			if (game.GameType is Campaign)
			{
				//GeneralUtility.Message("OnNewGameCreated", false, Colors.Magenta);
				MCMSettings.Settings.OnNewGameCreated();
				GameCreatedOrLoaded(game);
			}
		}
		catch (Exception exc)
		{
			GeneralUtility.Message($"ERROR: Adjustable Leveling failed at ({nameof(OnNewGameCreated)}): {exc.GetType()}: {exc.Message}\n{exc.StackTrace}");
		}
	}

	public override void OnGameLoaded(Game game, object initializerObject)
	{
		base.OnGameLoaded(game, initializerObject);
		GeneralUtility.Trace($"{nameof(AdjustableLeveling)}.{nameof(OnGameLoaded)}: gameType={game?.GameType?.GetType().Name}");

		try
		{
			if (game.GameType is Campaign)
			{
				//GeneralUtility.Message("OnGameLoaded", false, Colors.Magenta);
				MCMSettings.Settings.OnGameLoaded();
				GameCreatedOrLoaded(game);

				if (TaleWorlds.MountAndBlade.Module.CurrentModule.StartupInfo.IsContinueGame)
					MCMSettings.Settings.AttentionWindow(true);
			}
		}
		catch (Exception exc)
		{
			GeneralUtility.Message($"ERROR: Adjustable Leveling failed at ({nameof(OnGameLoaded)}): {exc.GetType()}: {exc.Message}\n{exc.StackTrace}");
		}
	}

	public override void OnGameEnd(Game game)
	{
		base.OnGameEnd(game);
		GeneralUtility.Trace($"{nameof(AdjustableLeveling)}.{nameof(OnGameEnd)}: gameType={game?.GameType?.GetType().Name}");

		try
		{
			if (game.GameType is Campaign)
			{
				//GeneralUtility.Message("OnGameEnd", false, Colors.Magenta);
				MCMSettings.Settings.OnGameEnd();
			}
		}
		catch (Exception exc)
		{
			GeneralUtility.Message($"ERROR: Adjustable Leveling failed at ({nameof(OnGameEnd)}): {exc.GetType()}: {exc.Message}\n{exc.StackTrace}");
		}
	}
	#endregion

	#region PRIVATE METHODS
	private void GameCreatedOrLoaded(Game game)
	{
		var _totalXp = typeof(HeroDeveloper).GetField("_totalXp", BindingFlags.NonPublic | BindingFlags.Instance);
		var characters = game.ObjectManager.GetObjectTypeList<CharacterObject>();
		var totalHeroesChecked = 0;
		var totalHeroesAdjusted = 0;
		var adjustedExamples = new StringBuilder();
		foreach (var character in characters)
		{
			if (character.IsHero
				&& character.HeroObject is Hero hero
				&& hero.HeroDeveloper is HeroDeveloper heroDeveloper)
			{
				totalHeroesChecked++;
				var level = hero.Level;
				var totalXp = heroDeveloper.TotalXp;
				var currXp = heroDeveloper.GetXpRequiredForLevel(level);
				var nextXp = heroDeveloper.GetXpRequiredForLevel(level + 1);

				// reset totalXp to half-way to next level if it is out of bounds for the current level
				if (level > 0 && (totalXp < currXp || totalXp > nextXp))
				{
					var newTotalXp = (currXp + nextXp) / 2;
					_totalXp.SetValue(heroDeveloper, newTotalXp);
					totalHeroesAdjusted++;
					if (totalHeroesAdjusted <= 5)
						adjustedExamples.Append($" [{hero?.StringId ?? hero?.Name?.ToString()} lvl={level} xp={totalXp}->{newTotalXp}]");
				}
			}
		}

		GeneralUtility.Trace($"{nameof(AdjustableLeveling)}.{nameof(GameCreatedOrLoaded)}: heroesChecked={totalHeroesChecked}, heroesAdjusted={totalHeroesAdjusted}.{adjustedExamples}");
	}

	private void CheckCompatibilityRequired(string[] moduleNames, string moduleName, Func<Func<CharacterDevelopmentModel>> initializeCompatibility)
	{
		if (!moduleNames.Contains(moduleName))
			return;

		GeneralUtility.Trace($"{nameof(AdjustableLeveling)}: detected compatibility module '{moduleName}'");

		if (_cdmInitializer != null)
		{
			GeneralUtility.Message($"ERROR: Adjustable Leveling found '{moduleName}', compatibility conflict detected!", false, Colors.Red, false);
			return;
		}

		_cdmInitializer = initializeCompatibility();
		GeneralUtility.Message($"INFO: Adjustable Leveling found '{moduleName}', applying compatibility", false, Colors.White, false);
		GeneralUtility.Trace($"{nameof(AdjustableLeveling)}: compatibility initializer assigned for '{moduleName}'");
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

			var sizeMb = totalBytes / (1024f * 1024f);
			var logDir = DebugTraceUtility.LogDirectoryPath ?? "(unknown)";
			var text =
				"Adjustable Leveling detected large log files.\n\n" +
				$"Combined size: {sizeMb:0.00} MB across {fileCount} file(s).\n" +
				$"Location: {logDir}\n\n" +
				"Consider disabling logging in MCM when not troubleshooting and deleting old log files.";

			InformationManager.ShowInquiry(new InquiryData(
				"Adjustable Leveling Log Size Warning",
				text,
				true,
				false,
				"OK",
				string.Empty,
				() => { },
				() => { }));

			_shownLargeLogWarning = true;
		}
		catch (Exception exc)
		{
			GeneralUtility.Message($"ERROR: Adjustable Leveling failed at ({nameof(ShowLargeLogWarningIfNeeded)}): {exc.GetType()}: {exc.Message}\n{exc.StackTrace}");
		}
	}
	#endregion
}
