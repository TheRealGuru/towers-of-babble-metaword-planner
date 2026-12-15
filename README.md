# Towers of Babble: Meta-word Planner

Plan your meta-words on the map as ghost tiles, then build the real towers on top.
The ghosts are only pictures: they don't block paths, shoot, harvest or count as buildings.

![A planned word following the cursor](images/plan.png)

## Install

1. Download [BepInEx 5.4.23.6 (win_x64)](https://github.com/BepInEx/BepInEx/releases/download/v5.4.23.6/BepInEx_win_x64_5.4.23.6.zip)
   and extract it into the game folder, next to `TowersOfBabble.exe`.
   (In Steam: right-click the game > Manage > Browse local files.)
2. Start the game once, then close it.
3. Download `MetawordPlanner.dll` from the [latest release](https://github.com/TheRealGuru/towers-of-babble-metaword-planner/releases/latest)
   and put it in `BepInEx\plugins`.

To uninstall, delete `MetawordPlanner.dll`.

## Use

Click **Plan** next to the Dictionary button (or press F10).

![The Plan button](images/button.png)

| | |
|---|---|
| Type | Spell the word |
| Tab | Switch between across and down |
| Click | Place it, then type the next one |
| Right-click | Clear the typed word, or remove a planned one |
| Esc | Clear the typed word, or leave plan mode |

Then build over the ghosts. Plans are saved per level.

![Real towers replacing the ghosts](images/build.png)

- **Blue:** still to build
- **Green:** right tower, or where the one you're holding fits
- **Red:** wrong tower, or can't build there
- **Amber:** mine the resource first

---

Unofficial fan-made plugin, not affiliated with the game's developer. Every release is
[built by GitHub](.github/workflows/build.yml) from the code in this repo.
