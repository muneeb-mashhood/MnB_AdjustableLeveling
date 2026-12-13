# Adjustable Leveling — Change Notes

## v2.1.1
- Settings from 1.x and 2.0 are carried over on first start, for the main menu and for each campaign. Values are converted to what they mean now; a 1.x file also switches on the 1.x level curve and the smooth learning rate, which 1.x always used. The old files are left as they are.
- Settings from 2.0 are used unless they were never changed; then the 1.x file is used if there is one.

## v2.1.0
Brings back the settings and the settings screen of 1.x, running on the 2.0 engine for Bannerlord 1.5.7.

- The settings screen is laid out as in 1.x again: Character Leveling, Skill Leveling (with the per-skill groups), Other, Smithing Research, with the 1.x names.
- Maximum level, levels per attribute point, focus points per level, attribute and focus maximums, starting points and the learning limit per attribute and focus point are plain numbers that are applied as set. Their defaults are the base game's values (62, 4, 1, 10, 5, 15, 5 and 10 / 30; 11 starting focus points with War Sails), so a fresh install plays like the base game.
- "Faster Leveling Curve" is back: 40.7 million XP in total for level 62. With it off, levels need the game's own XP.
- "Reset settings from defaults JSON" is back. The JSON file is created with the defaults on first use.
- Kept from 2.0: the custom level curve, the smooth learning rate, and XP sliders for the skills of War Sails and overhauls. All are off or 1.00 by default.
- Switching the level curve no longer asks for a restart. Hero XP is fitted to the new curve at once, so nobody gets sudden level-ups.
- New guide page with interactive charts, every setting and the calculations: https://muneeb-mashhood.github.io/MnB_AdjustableLeveling/
## v2.0.0
Built for Bannerlord 1.5.7. The mod now sits on top of whatever leveling rules are already loaded (base game, War Sails, TAOM, The Old Realms, or any other overhaul) instead of replacing them.

**Defaults change nothing.** Every setting starts neutral: multipliers are x1.00 and hard values are 0, which means "use the value of the game or the loaded overhaul". You only get a difference where you move a slider.

**Settings from 1.x are not carried over**, because their meaning changed. To get the 1.x behaviour back:
- Level curve: switch on *Use Custom Level Curve*. Base 25 / exponent 3 is the old default curve, base 500 / exponent 2 is the old "faster" curve. With the curve off, levels need the game's XP, which is far more (about 2 billion for level 62 instead of 95 million).
- Learning rate: switch on *Use Smooth Learning Rate*.
- Learning limits are now multipliers on the game's values (10 per attribute point, 30 per focus point) plus a base learning limit.

Changes:
- Maximum level, levels per attribute point, focus points per level, attribute and focus maximums and starting points: 0 uses the game's value, any other number replaces it.
- Custom level curve with a free base and exponent. Levels whose total XP would not fit in the game's XP counter (about 2.1 billion) are reported as unreachable instead of overflowing.
- War Sails' extra starting focus points and TAOM's learning rate floor are kept, because their models stay active underneath.
- Skill XP multipliers no longer touch skill levels the game sets directly (character creation, fixed skill rewards), only XP that is earned.
- Skills of any overhaul get their own XP sliders: they are picked up when a campaign is loaded and appear after the next game start. War Sails and The Old Realms skills appear right away when those are active.
- Free build research is now a plain multiplier on the game's value (default x1.00).
- Reset button sets everything back to the neutral defaults. The defaults JSON file is gone.
- Simplified Chinese added; German redone. All texts are translated, including the log and reset options.
- Harmony and MCM are no longer shipped inside the module; they come from their own modules.
- War Sails, TAOM and The Old Realms are declared as optional dependencies, so launchers load them first. For any other overhaul, move this mod below it; the mod warns in-game if it is not on top.
- Problems are always written to the log; detailed XP logging stays opt-in.

## v1.13.4
- Added optional compatibility support for The Old Realms (TOR) mod.
- All TOR custom skills (Faith, Gunpowder, Spellcraft) now appear in MCM skill modifier groups when TOR is installed.
- Fixed Spellcraft skill XP modifier not applying correctly due to naming mismatch (SpellCraft vs Spellcraft).
- Added runtime fallback resolution so TOR skills that are not yet initialized at startup are correctly bound when XP is first awarded.
- Mod remains fully functional without TOR installed; no hard dependency introduced.
- Added `adjustableleveling.defaults.json` in ModuleData — allows customizing default settings values without recompiling.
- "Reset All Settings" MCM button now loads from the defaults JSON instead of hard-coded values. Renamed to "Reset from JSON".
- Changed default values: LearningLimitIncreasePerAttributePoint 3→10, LearningLimitIncreasePerFocusPoint 50→30, BaseLearningLimit 50→0.

## v1.13.3
- Removed the startup version alert popup and its MCM toggle.
- Cleaned up related localization keys and persisted settings data.
- Updated release metadata for the current build.

## v1.13.2
- Localization and release notes update.

## v1.13.0
- Initial release.
