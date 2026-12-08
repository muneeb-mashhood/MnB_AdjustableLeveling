using System;
using TaleWorlds.Library;

namespace AdjustableLeveling.Utility
{
	public static class GeneralUtility
	{
		/// <summary>Routine detail: written only when logging is enabled in the mod options.</summary>
		public static void Trace(string s) => DebugTraceUtility.Log(s);

		public static void TraceThrottled(string key, string s, float minSeconds = 1f) =>
			DebugTraceUtility.LogThrottled(key, s, minSeconds);

		public static void TraceOnce(string key, string s) => DebugTraceUtility.LogOnce(key, s);

		/// <summary>Always written to the log, whatever the logging setting.</summary>
		public static void Info(string s) => DebugTraceUtility.LogAlways(s);

		/// <summary>A problem: always written to the log (with the exception), and shown in red on screen.</summary>
		public static void Error(string where, Exception exc)
		{
			DebugTraceUtility.LogAlways($"ERROR at {where}: {exc}");
			Message($"Adjustable Leveling: error at {where} ({exc.GetType().Name}), see log.", Colors.Red);
		}

		/// <summary>Shown on screen and always written to the log.</summary>
		public static void Message(string s, Color? color = null)
		{
			try
			{
				DebugTraceUtility.LogAlways(s);
				InformationManager.DisplayMessage(new InformationMessage(s, color ?? Colors.White));
			}
			catch
			{
			}
		}
	}
}
