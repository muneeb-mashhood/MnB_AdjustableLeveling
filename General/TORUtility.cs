using AdjustableLeveling.Leveling;
using AdjustableLeveling.Settings;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.Core;
using TaleWorlds.ObjectSystem;

namespace AdjustableLeveling.Utility;

public static class TORUtility
{
	private static readonly Dictionary<string, string> KnownLocalizedNames = new(StringComparer.InvariantCultureIgnoreCase)
	{
		["Faith"] = "{=tor_skill_faith_str}Faith",
		["Gunpowder"] = "{=tor_skill_gunpowder_str}Gunpowder",
		["Spellcraft"] = "{=tor_skill_spellcraft_str}Spellcraft",
	};

	private static readonly Dictionary<string, string[]> KnownSkillAliases = new(StringComparer.InvariantCultureIgnoreCase)
	{
		["Faith"] = new[] { "Faith" },
		["Gunpowder"] = new[] { "Gunpowder", "GunPowder" },
		["Spellcraft"] = new[] { "Spellcraft", "SpellCraft" },
	};

  public static Func<CharacterDevelopmentModel> InitializeCompatibility()
  {
    try
    {
      GeneralUtility.Trace($"{nameof(TORUtility)}.{nameof(InitializeCompatibility)}: begin");

      var registeredSkillIds = new HashSet<string>(StringComparer.InvariantCultureIgnoreCase);
      var torSkillsType = Type.GetType("TOR_Core.CharacterDevelopment.TORSkills, TOR_Core", throwOnError: false);
      if (torSkillsType == null)
      {
        GeneralUtility.Message("WARNING: TOR_Core detected but TOR skills type was not found. Falling back to native character development model.", false);
        GeneralUtility.Trace($"{nameof(TORUtility)}.{nameof(InitializeCompatibility)}: TOR skills type missing, using fallback TOR skill registration");
      }
      else
      {
        GeneralUtility.Trace($"{nameof(TORUtility)}.{nameof(InitializeCompatibility)}: TOR skills type found: {torSkillsType.FullName}");
        RegisterSkillsFromType(torSkillsType, registeredSkillIds);
      }

      RegisterKnownSkills(registeredSkillIds);

      GeneralUtility.Trace($"{nameof(TORUtility)}.{nameof(InitializeCompatibility)}: TOR skill registration completed (count={registeredSkillIds.Count})");
    }
    catch (Exception exc)
    {
      GeneralUtility.Message($"ERROR: Adjustable Leveling failed at ({nameof(TORUtility)}.{nameof(InitializeCompatibility)}): {exc.GetType()}: {exc.Message}\n{exc.StackTrace}");
    }

    return () => new AdjustableCharacterDevelopmentModel();
  }

  private static void RegisterSkillsFromType(Type torSkillsType, HashSet<string> registeredSkillIds)
  {
    var skillProperties = torSkillsType
      .GetProperties(BindingFlags.Public | BindingFlags.Static)
      .Where(p => typeof(SkillObject).IsAssignableFrom(p.PropertyType));

    foreach (var property in skillProperties)
    {
      var canonicalId = CanonicalizeSkillId(property.Name);
      var localizedName = ResolveLocalizedName(canonicalId);
      RegisterSkill(canonicalId, localizedName, registeredSkillIds, () => ResolveSkillFromProperty(property, canonicalId));
    }
  }

  private static void RegisterKnownSkills(HashSet<string> registeredSkillIds)
  {
    RegisterSkill("Faith", ResolveLocalizedName("Faith"), registeredSkillIds, () => ResolveSkillByKnownAliases("Faith"));
    RegisterSkill("Gunpowder", ResolveLocalizedName("Gunpowder"), registeredSkillIds, () => ResolveSkillByKnownAliases("Gunpowder"));
    RegisterSkill("Spellcraft", ResolveLocalizedName("Spellcraft"), registeredSkillIds, () => ResolveSkillByKnownAliases("Spellcraft"));
  }

  private static void RegisterSkill(string id, string localizedName, HashSet<string> registeredSkillIds, Func<SkillObject> getter)
  {
    try
    {
      if (registeredSkillIds.Contains(id))
        return;

      if (MCMSettings.Settings.AddSkillIfMissing(id, localizedName, getter))
      {
        registeredSkillIds.Add(id);
        GeneralUtility.Trace($"{nameof(TORUtility)}: registered TOR skill '{id}'");
      }
    }
    catch (Exception exc)
    {
      GeneralUtility.Message($"ERROR: Failed to register TOR skill '{id}': {exc.GetType()}: {exc.Message}\n{exc.StackTrace}");
    }
  }

  private static SkillObject ResolveSkillFromProperty(PropertyInfo property, string canonicalId)
  {
    try
    {
    var skill = (SkillObject)property.GetValue(null);
    if (skill != null)
      return skill;

    return ResolveSkillByKnownAliases(canonicalId);
    }
    catch (Exception exc)
    {
    GeneralUtility.Message($"ERROR: Failed to resolve TOR skill '{canonicalId}' from property '{property?.Name}': {exc.GetType()}: {exc.Message}\n{exc.StackTrace}");
    return ResolveSkillByKnownAliases(canonicalId);
    }
  }

  private static SkillObject ResolveSkillByKnownAliases(string id)
  {
    if (string.IsNullOrWhiteSpace(id))
      return null;

    if (!KnownSkillAliases.TryGetValue(id, out var aliases))
      aliases = new[] { id };

    foreach (var alias in aliases)
    {
      try
      {
        var skill = MBObjectManager.Instance?.GetObject<SkillObject>(alias);
        if (skill != null)
          return skill;
      }
      catch
      {
      }
    }

    return null;
  }

  private static string ResolveLocalizedName(string id)
  {
    if (KnownLocalizedNames.TryGetValue(id, out var localizedName))
      return localizedName;

    return id;
  }

  private static string CanonicalizeSkillId(string id)
  {
    if (id.Equals("GunPowder", StringComparison.InvariantCultureIgnoreCase))
      return "Gunpowder";
    if (id.Equals("SpellCraft", StringComparison.InvariantCultureIgnoreCase))
      return "Spellcraft";

    return id;
  }
}
