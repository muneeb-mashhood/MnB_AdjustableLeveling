using AdjustableLeveling.Settings;
using System;
using System.Collections.Generic;
using System.IO;

namespace AdjustableLeveling.Utility
{
	/// <summary>Writes the mod's log file. Errors are always written; routine detail only when logging is enabled.</summary>
	public static class DebugTraceUtility
	{
		public const string LogFilePrefix = "AdjustableLeveling";

		public static bool Enabled { get; set; } = false;

		public static readonly string ConfigsPath = Path.Combine(
			Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
			"Mount and Blade II Bannerlord",
			"Configs");

		private static readonly string LogPath = Path.Combine(ConfigsPath, "ModLogs", "AdjustableLeveling.log");

		public static string LogDirectoryPath => Path.GetDirectoryName(LogPath);

		private static readonly object _lock = new object();
		private static readonly Dictionary<string, DateTime> _lastLogByKey = new Dictionary<string, DateTime>();
		private static readonly HashSet<string> _loggedOnceKeys = new HashSet<string>();

		public static void Log(string message)
		{
			if (IsEnabled())
				LogAlways(message);
		}

		public static void LogAlways(string message)
		{
			try
			{
				AppendLine($"[AdjustableLeveling][{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] {message}");
			}
			catch
			{
			}
		}

		public static void LogThrottled(string key, string message, float minSeconds = 1f)
		{
			if (!IsEnabled())
				return;

			try
			{
				var now = DateTime.UtcNow;
				lock (_lock)
				{
					if (_lastLogByKey.TryGetValue(key, out var last)
						&& (now - last).TotalSeconds < minSeconds)
						return;

					_lastLogByKey[key] = now;
				}

				LogAlways(message);
			}
			catch
			{
			}
		}

		public static void LogOnce(string key, string message)
		{
			if (!IsEnabled())
				return;

			try
			{
				lock (_lock)
				{
					if (!_loggedOnceKeys.Add(key))
						return;
				}

				LogAlways(message);
			}
			catch
			{
			}
		}

		public static (long TotalBytes, int FileCount) GetCombinedLogSize()
		{
			try
			{
				var dir = LogDirectoryPath;
				if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir))
					return (0L, 0);

				long total = 0;
				int count = 0;
				foreach (var path in Directory.GetFiles(dir, "*", SearchOption.TopDirectoryOnly))
				{
					var fileName = Path.GetFileName(path);
					if (string.IsNullOrWhiteSpace(fileName))
						continue;
					if (!fileName.StartsWith(LogFilePrefix, StringComparison.OrdinalIgnoreCase))
						continue;
					if (fileName.IndexOf(".log", StringComparison.OrdinalIgnoreCase) < 0)
						continue;

					total += new FileInfo(path).Length;
					count++;
				}

				return (total, count);
			}
			catch
			{
				return (0L, 0);
			}
		}

		/// <summary>
		/// TEMP-LOG: test phase switch. While true, routine detail and the extra test output are written
		/// whatever the logging setting says. Set to false (and remove the TEMP-LOG blocks) after testing.
		/// </summary>
		public static readonly bool TemporaryVerbose = false;

		private static bool IsEnabled()
		{
			if (TemporaryVerbose)
				return true;

			try
			{
				if (MCMSettings.Settings != null)
					return MCMSettings.Settings.EnableLogging;
			}
			catch
			{
			}

			return Enabled;
		}

		private static void AppendLine(string line)
		{
			lock (_lock)
			{
				var dir = Path.GetDirectoryName(LogPath);
				if (!string.IsNullOrWhiteSpace(dir))
					Directory.CreateDirectory(dir);

				File.AppendAllText(LogPath, line + Environment.NewLine);
			}
		}
	}
}
