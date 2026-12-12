# Adjustable Leveling

Set how fast characters level, how far skills can be trained, and how much XP skills, troops and smithing research give. Built for Bannerlord 1.5.7.

**Guide with interactive charts, every setting, the calculations and a comparison with the base game:** https://muneeb-mashhood.github.io/MnB_AdjustableLeveling/ (source: [docs/index.html](docs/index.html))

[Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3665042349) · [Nexus Mods](https://www.nexusmods.com/mountandblade2bannerlord/mods/10043)

## Defaults

Every setting starts at the game's own value, so a fresh install plays like the base game. The mod works on top of the leveling rules that are loaded (base game, War Sails, TAOM, The Old Realms or another overhaul). Hard values such as the maximum level or points per level are applied exactly as set, so they replace an overhaul's own numbers.

## Requirements

- Harmony
- MCM (Mod Configuration Menu) v5
- Load order: below War Sails and below any overhaul.

Languages: English, German, Simplified Chinese.

Settings changed from the main menu are used for new campaigns. Settings changed inside a campaign are saved for that campaign only. No restart is needed.

## Settings

**Character Leveling**

| Setting | What it does | Default |
|---|---|---|
| Faster Leveling Curve | 500 x level^2 XP per level; level 62 needs 40.7 million XP in total | Off |
| Use Custom Level Curve, Base, Exponent | XP for level N = Base x N^Exponent | Off |
| Maximum Character Level | Up to 1024. Levels above 62 need the faster or the custom curve | 62 |
| Character Level XP Modifier | How much skill XP counts towards character levels | 1.00 |
| Levels per Attribute Point | Levels needed for one attribute point | 4 |
| Focus Points per Level | Focus points gained per level | 1 |
| Max Attribute Points for Attribute | Cap per attribute | 10 |
| Max Focus Points for Skill | Cap per skill. The character screen draws at most 5 | 5 |
| Attribute / Focus Points at Start | Points a new character starts with | Game values |

**Skill Leveling**

| Setting | What it does | Default |
|---|---|---|
| Base Learning Limit | Learning limit with no attribute or focus points | 0 |
| Learning Limit Increase per Attribute Point | Added per attribute point above 1 | 10 |
| Learning Limit Increase per Focus Point | Added per focus point | 30 |
| Use Smooth Learning Rate | Replaces the game's learning rate with one that falls gradually to zero at the limit | Off |
| Minimum / Maximum Learning Rate | Bounds on the learning rate. A minimum above 0 means skills never stop improving | Game values |
| Skill XP Modifier | For the player, NPCs, clan members and companions | 1.00 |
| Per-skill modifiers | For every skill, separately for each of those four groups | 1.00 |

**Other**

| Setting | What it does | Default |
|---|---|---|
| Troop XP Modifier | XP troops gain towards upgrades | 1.00 |
| Part Research Modifier | Smithing part research from smithing and smelting | 1.00 |
| Free Build Part Research Modifier | Part research in free build mode | 1.00 |
| Reset settings from defaults JSON | Sets everything back to the values in the mod's defaults file | |
| Enable Logging | Writes what the mod does to `Configs\ModLogs\AdjustableLeveling.log` | Off |

## Calculations

Level curves (total XP for level 62):

| Curve | XP for the next level | Total for level 62 |
|---|---|---|
| Game | previous step + 1,000 + 20% | 2,027,685,990 |
| Faster Leveling Curve | 500 x level^2 | 40,687,500 |
| Custom 25 / 3 (the 1.x curve) | 25 x level^3 | 95,355,225 |

XP:

    skill XP = raw XP x hero modifier x skill modifier x learning rate
    level XP = raw XP x hero modifier x skill modifier x Character Level XP Modifier

Learning limit:

    limit = Base Learning Limit + (attribute - 1) x per attribute point + focus x per focus point

Learning rate of the base game:

    rate = 1.25 x (1 + 0.4 x attribute + focus), dropping steeply once the skill passes the limit

Smooth learning rate, where `left` is the share of the way to the limit that remains (1 at skill 0, 0 at the limit):

    rate = (0.25 + 0.5 x left) x attribute + (0.5 + left) x focus      up to the base + focus part of the limit
    rate = (0.25 x attribute + 0.5 x focus) x left                    after it

The guide page charts both rates for any attribute and focus points.

## When to use which setting

| You want | Set |
|---|---|
| The original Adjustable Leveling 1.x behaviour | Custom curve 25 / 3 (or the faster curve), Use Smooth Learning Rate on, learning limits 50 / 3 / 50 |
| Faster character levels only | Faster Leveling Curve on, or Character Level XP Modifier above 1 |
| Levels above 62 | Faster or custom curve, then raise Maximum Character Level |
| Skills that never stop improving | Minimum Learning Rate above 0 |
| Stronger companions, unchanged player | Skill XP Modifier for companions and clan members |
| Faster troop upgrades | Troop XP Modifier |

## Adding to a running campaign or switching the level curve

Create a backup save first. Heroes keep their level when the curve changes. A hero whose total XP no longer fits that level is set to halfway to the next level, so nobody gets sudden level-ups.

## Credits

- Original mod, design and code: Syrus ([Steam](https://steamcommunity.com/profiles/76561197969125530), XT-0xFF on GitHub). The smooth learning rate, the 25 / 3 and 500 / 2 level curves and the modifier system are theirs. Original: [Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=2896410558) · [GitHub](https://github.com/XT-0xFF/MBAdjustableLeveling) · [Nexus Mods](https://www.nexusmods.com/mountandblade2bannerlord/mods/6519)
- Continued with the author's permission by Muneeb Mirza: update to the current game version, War Sails and overhaul support, custom level curve, maintenance.
- Sister mod: [Adjustable Bandits](https://github.com/muneeb-mashhood/MnB_AdjustableBandit)

## Build and Deploy

- Release: `.vscode/build-release.ps1` (restore + build, then deploys to your Bannerlord Modules folder).
- Steam Workshop: `_Workshop/WorkshopUpdate.bat`.
- Steam description texts (English, German, Chinese, Turkish): `docs/steam-description*.txt`.
