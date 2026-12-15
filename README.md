# Towers of Babble: Meta-word Planner

Plan your meta-words on the map as ghost tiles, then build the real towers on top.
The ghosts are only pictures: they don't block paths, shoot, harvest or count as buildings.

![A planned word following the cursor](images/plan.png)

## Install

**1. Open the game folder.** In Steam, right-click **Towers of Babble** > **Manage** > **Browse local files**.
It's usually here:

```
C:\Program Files (x86)\Steam\steamapps\common\Towers of Babble
```

**2. Add BepInEx** (the mod loader). Download
[BepInEx_win_x64_5.4.23.6.zip](https://github.com/BepInEx/BepInEx/releases/download/v5.4.23.6/BepInEx_win_x64_5.4.23.6.zip),
open it, and copy everything inside into the game folder.

**3. Start the game from Steam, then close it.** This creates the `plugins` folder.

**4. Add the plugin.** Download
[MetawordPlanner.dll](https://github.com/TheRealGuru/towers-of-babble-metaword-planner/releases/latest/download/MetawordPlanner.dll)
and put it in `BepInEx\plugins`. You should end up with this:

```
Towers of Babble\
├── TowersOfBabble.exe
├── winhttp.dll
├── doorstop_config.ini
└── BepInEx\
    └── plugins\
        └── MetawordPlanner.dll
```

**5. Play as normal from Steam.** There are no launch options to set. Start a level and you'll see a **Plan** button
next to Dictionary.

No button? Check that `winhttp.dll` is right next to `TowersOfBabble.exe`, not inside another folder.

To update, replace `MetawordPlanner.dll` with the new one. To uninstall, delete it.

## Use

Click **Plan** next to the Dictionary button (or press F10).

![The Plan button](images/button.png)

| Do this | What happens |
|---|---|
| Type | Spell the word |
| Tab | Rotate it |
| Click | Place it, then type the next one |
| Drag a planned word | Move it (Tab rotates it while you drag) |
| Right-click | Clear the typed word, or remove a planned one |
| Esc | Clear the typed word, or leave plan mode |

Then build over the ghosts. Plans are saved per level.

![Real towers replacing the ghosts](images/build.png)

- **Blue:** still to build
- **Green:** where the tower you're holding fits
- **Nothing:** the right tower is built
- **Red:** wrong tower, or can't build there
- **Amber:** mine the resource first

---

Unofficial fan-made plugin, not affiliated with the game's developer. Every release is
[built by GitHub](.github/workflows/build.yml) from the code in this repo. [MIT licence](LICENSE).
