using AdjustableLeveling.Utility;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TaleWorlds.CampaignSystem.Extensions;

namespace AdjustableLeveling.Settings
{
	public sealed class SkillInfo
	{
		[JsonProperty("id")]
		public string Id { get; set; }

		/// <summary>Display name; may carry a game localization id such as "{=PiHpR4QL}One Handed".</summary>
		[JsonProperty("name")]
		public string Name { get; set; }

		public SkillInfo()
		{
		}

		public SkillInfo(string id, string name)
		{
			Id = id;
			Name = name;
		}
	}

	/// <summary>
	/// The list of skills that get their own XP sliders. The mod options are built at the main menu, before
	/// any campaign (and therefore any skill) exists, so the list comes from three places: the base game's
	/// skills, the skills of War Sails and The Old Realms when those are active, and every other skill that
	/// was found in a campaign earlier. The last part is what makes skills of any overhaul show up without
	/// the mod knowing that overhaul: they are written to a small file when a campaign is loaded and get
	/// their sliders from the next game start on.
	/// </summary>
	public static class SkillCatalog
	{
		public static readonly string DiscoveredSkillsPath = Path.Combine(
			DebugTraceUtility.ConfigsPath, "ModSettings", "AdjustableLeveling", "DiscoveredSkills.json");

		private static readonly SkillInfo[] BaseGameSkills =
		{
			// VIGOR
			new SkillInfo("OneHanded", "{=PiHpR4QL}One Handed"),
			new SkillInfo("TwoHanded", "{=t78atYqH}Two Handed"),
			new SkillInfo("Polearm", "{=haax8kMa}Polearm"),
			// CONTROL
			new SkillInfo("Bow", "{=5rj7xQE4}Bow"),
			new SkillInfo("Crossbow", "{=TTWL7RLe}Crossbow"),
			new SkillInfo("Throwing", "{=2wclahIJ}Throwing"),
			// ENDURANCE
			new SkillInfo("Riding", "{=p9i3zRm9}Riding"),
			new SkillInfo("Athletics", "{=skZS2UlW}Athletics"),
			new SkillInfo("Crafting", "{=smithingskill}Smithing"),
			// CUNNING
			new SkillInfo("Scouting", "{=LJ6Krlbr}Scouting"),
			new SkillInfo("Tactics", "{=m8o51fc7}Tactics"),
			new SkillInfo("Roguery", "{=V0ZMJ0PX}Roguery"),
			// SOCIAL
			new SkillInfo("Charm", "{=EGeY1gfs}Charm"),
			new SkillInfo("Leadership", "{=HsLfmEmb}Leadership"),
			new SkillInfo("Trade", "{=GmcgoiGy}Trade"),
			// INTELLIGENCE
			new SkillInfo("Steward", "{=stewardskill}Steward"),
			new SkillInfo("Medicine", "{=JKH59XNp}Medicine"),
			new SkillInfo("Engineering", "{=engineeringskill}Engineering"),
		};

		private static readonly SkillInfo[] WarSailsSkills =
		{
			new SkillInfo("Mariner", "Mariner"),
			new SkillInfo("Boatswain", "Boatswain"),
			new SkillInfo("Shipmaster", "Shipmaster"),
		};

		private static readonly SkillInfo[] OldRealmsSkills =
		{
			new SkillInfo("Faith", "{=tor_skill_faith_str}Faith"),
			new SkillInfo("Gunpowder", "{=tor_skill_gunpowder_str}Gunpowder"),
			new SkillInfo("Spellcraft", "{=tor_skill_spellcraft_str}Spellcraft"),
		};

		/// <summary>Skills to build sliders for, without duplicates (skill ids are compared ignoring case).</summary>
		public static List<SkillInfo> GetSkills(IEnumerable<string> activeModules)
		{
			var modules = new HashSet<string>(activeModules ?? Enumerable.Empty<string>(), StringComparer.OrdinalIgnoreCase);
			var result = new List<SkillInfo>();
			var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

			void add(IEnumerable<SkillInfo> skills)
			{
				foreach (var skill in skills)
				{
					if (skill == null || string.IsNullOrWhiteSpace(skill.Id) || !seen.Add(skill.Id))
						continue;
					result.Add(new SkillInfo(skill.Id, string.IsNullOrWhiteSpace(skill.Name) ? skill.Id : skill.Name));
				}
			}

			add(BaseGameSkills);
			if (modules.Contains("NavalDLC"))
				add(WarSailsSkills);
			if (modules.Any(m => m.StartsWith("TOR_", StringComparison.OrdinalIgnoreCase)))
				add(OldRealmsSkills);
			add(LoadDiscovered());
			return result;
		}

		/// <summary>
		/// Called once a campaign is running: stores every skill that is not a base game skill, so that the
		/// stored list always mirrors the mods that were active last time. Returns the skills that are in the
		/// campaign but have no sliders yet.
		/// </summary>
		public static List<SkillInfo> RecordCampaignSkills(Func<string, bool> hasSliders)
		{
			var missing = new List<SkillInfo>();
			try
			{
				var baseIds = new HashSet<string>(BaseGameSkills.Select(s => s.Id), StringComparer.OrdinalIgnoreCase);
				var found = new List<SkillInfo>();
				foreach (var skill in Skills.All)
				{
					var id = skill?.StringId;
					if (string.IsNullOrWhiteSpace(id))
						continue;
					var info = new SkillInfo(id, skill.Name?.ToString() ?? id);
					if (!baseIds.Contains(id))
						found.Add(info);
					if (!hasSliders(id))
						missing.Add(info);
				}

				var stored = LoadDiscovered();
				var same = stored.Count == found.Count
					&& stored.Select(s => s.Id).SequenceEqual(found.Select(s => s.Id), StringComparer.OrdinalIgnoreCase);
				if (!same)
				{
					Directory.CreateDirectory(Path.GetDirectoryName(DiscoveredSkillsPath));
					File.WriteAllText(DiscoveredSkillsPath, JsonConvert.SerializeObject(found, Formatting.Indented));
					GeneralUtility.Info($"skills: stored {found.Count} non-base-game skill(s) in '{DiscoveredSkillsPath}': {string.Join(", ", found.Select(s => s.Id))}");
				}
			}
			catch (Exception exc)
			{
				GeneralUtility.Error(nameof(RecordCampaignSkills), exc);
			}
			return missing;
		}

		private static List<SkillInfo> LoadDiscovered()
		{
			try
			{
				if (File.Exists(DiscoveredSkillsPath))
					return JsonConvert.DeserializeObject<List<SkillInfo>>(File.ReadAllText(DiscoveredSkillsPath)) ?? new List<SkillInfo>();
			}
			catch (Exception exc)
			{
				GeneralUtility.Info($"skills: could not read '{DiscoveredSkillsPath}': {exc.Message}");
			}
			return new List<SkillInfo>();
		}
	}
}
