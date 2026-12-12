using System;
using System.Collections.Generic;
using System.Linq;

namespace AdjustableLeveling.Settings
{
	/// <summary>
	/// The numbers the game itself uses. They are the defaults of the plain-number settings; the settings
	/// themselves are always applied as they are set.
	/// </summary>
	public static class GameValues
	{
		public const string MaxCharacterLevel = "MaxCharacterLevel";
		public const string LevelsPerAttributePoint = "LevelsPerAttributePoint";
		public const string FocusPointsPerLevel = "FocusPointsPerLevel";
		public const string MaxAttribute = "MaxAttribute";
		public const string MaxFocusPerSkill = "MaxFocusPerSkill";
		public const string AttributePointsAtStart = "AttributePointsAtStart";
		public const string FocusPointsAtStart = "FocusPointsAtStart";

		public static readonly string[] Keys =
		{
			MaxCharacterLevel, LevelsPerAttributePoint, FocusPointsPerLevel, MaxAttribute, MaxFocusPerSkill,
			AttributePointsAtStart, FocusPointsAtStart
		};

		/// <summary>Learning limit the base game gives per attribute point and per focus point.</summary>
		public const int LearningLimitPerAttributePoint = 10;
		public const int LearningLimitPerFocusPoint = 30;

		private static bool _warSails;

		/// <summary>Call once with the active module list before the settings are created.</summary>
		public static void SetModules(IEnumerable<string> activeModules)
		{
			_warSails = activeModules != null && activeModules.Any(m => string.Equals(m, "NavalDLC", StringComparison.OrdinalIgnoreCase));
		}

		public static int Get(string key)
		{
			switch (key)
			{
				case MaxCharacterLevel: return 62;
				case LevelsPerAttributePoint: return 4;
				case FocusPointsPerLevel: return 1;
				case MaxAttribute: return 10;
				case MaxFocusPerSkill: return 5;
				case AttributePointsAtStart: return 15;
				// War Sails starts heroes with more focus points.
				case FocusPointsAtStart: return _warSails ? 11 : 5;
				default: return 0;
			}
		}
	}
}