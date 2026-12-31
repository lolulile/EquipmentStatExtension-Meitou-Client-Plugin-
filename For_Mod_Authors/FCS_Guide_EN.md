# Creating ESE equipment mods

RE_Kenshi ESE 0.0.147 / Meitou ESE 0.0.42 for Meitou 0.57.0

Players can skip editor setup. Authors should configure the Kenshi installation that runs the Forgotten Construction Set (FCS). You can edit in the Steam installation and test the same equipment mod in Meitou.

## 1. Enable the fields

**For_Mod_Authors/fcs.def contains extension fields only. Never overwrite the main Kenshi/fcs.def with this file.**

- If your RE_Kenshi editor already shows these fields, reuse it. Compare older definitions with FCS_Fields.csv for missing keys. Avoid loading two copies.
- With FCS Extended, close FCS and place one fcs.def in the ESE mod folder under the editor installation’s local mods directory, for example mods/Lolu_ESE_Meitou/fcs.def. A separate game installation or Workshop download directory does not automatically configure your editor.
- With stock FCS, back up the original definition. Use a text editor to merge the shared six-type block, then add armour penetration once under damage in CROSSBOW. Keep other mods’ entries and the original encoding. Move the key if already present under ESE Crossbow Damage. Recheck after Steam file verification.


## 2. Edit an item

1. Open FCS and mark your own mod ACTIVE. Load the source mod if editing its items.
2. Open an item. If necessary, select […] in the upper right and choose Add Missing Fields (Add Missing Field in some versions).
3. Try ese strength mult = 1.2 and ese strength bonus = -2 on a backpack. With no other effects, Strength 20 becomes 22. Multipliers stack multiplicatively and bonuses add together. Apply the multiplier first.
4. Save, reopen and check the values. Avoid Cleanup → Remove deprecated fields when the definitions are absent. It can strip custom fields.
5. Enable your mod with the appropriate ESE runtime in the test installation. Compare equipped and unequipped values. Tell players which runtime to use.

## 3. Reference

The 63 shared keys cover ARMOUR, WEAPON, CROSSBOW, CONTAINER, ITEM and LIMB_REPLACEMENT. Use ITEM for equippable items such as belts. See FCS_Fields.csv for exact keys and defaults.

- The 27 skills use bonus = 0 and mult = 1 as neutral defaults. Use bonus for new mods. The legacy strength add and dexterity add keys remain readable.
- Hunger, healing and indoor combat speed default to 1. Negative hunger multipliers restore hunger. Indoor combat speed does not accelerate crossbow reloads in Meitou.
- Darkness penalty reduction and critical hit chance default to 0. Use 0.25 for 25%.
- Each weather protection defaults to -1 to inherit the original value. Zero removes the protection. A value of 0.3 replaces it with 30%.
- Field 64 is armour penetration under CROSSBOW → damage. Zero is neutral. A value of 0.2 reduces harpoon resistance by 20%. Negative values are valid.
