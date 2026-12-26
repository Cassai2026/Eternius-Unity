# Eternius

A fantasy action game made in Unity. You fight through gates on broken platforms high above nothing, beat the god or monster at the end of each one, and earn new gear and new forms. This is a work in progress.

## Play it (Windows)

There is no public download yet. When there is, the link will go here.

1. Download the zip and unzip the whole folder. Do not run the game from inside the zip.
2. Open the folder and double-click the game's `.exe` file.
3. Windows may say the publisher is unknown, because the game is not signed. If you got it from the official link, choose **More info**, then **Run anyway**.

**What you need:** 64-bit Windows, a mouse and a keyboard. The minimum graphics card and memory have not been worked out yet.

### Controls

You can change the action keys in the game: press **K**.

| Action | Key |
|---|---|
| Move | W A S D, right-click the ground, or hold both mouse buttons |
| Turn the camera | Hold the right mouse button and drag |
| Jump / Dash | Space / Left Shift |
| Attack | Left mouse button or F |
| Next target | Tab |
| Interrupt | G |
| Hero powers | Q, E, R |
| Awakened form | T |
| Chain lightning, Frost ring, Meteor, Mend | 1, 2, 3, 4 |
| Health potion / Mana potion | 5 / 6 |
| Character and gear | C |
| Menu | Esc |

## Open the project

1. Install [Unity Hub](https://unity.com/download), then use it to install Unity **6000.7.1f1**. Another version may change the project's files.
2. Clone this repository. It is well over 1 GB, so the first copy takes a while.
3. In Unity Hub choose **Add**, pick the folder, and open it. The first opening is slow while Unity imports everything.
4. Open `Assets/Scenes/StartMenu.unity` and press **Play**.

**Seven characters are not in the repository.** Maria, Paladin, Maw, Warrok, Ganfaul, the demon and the skeleton are left out of `Assets/Eternius/Models/Characters` and `Assets/Eternius/Textures/Characters` on purpose, because their files may not be shared.

### Where things are

| Folder | What it holds |
|---|---|
| `Assets/Eternius/Scripts` | The game's code |
| `Assets/StreamingAssets/Eternius/Levels` | The levels, as data files |
| `Assets/Eternius/Models` | Heroes, monsters, bosses, scenery and gear |
| `Tools` | Python scripts that write the level files and prepare models |

After adding a model, run **Eternius > Rebuild Asset Catalog** in Unity, or the game will not find it.

## Credits and licences

Free to use, CC0 1.0 (licence or source note kept with the files):

- Dungeon Remastered and Skeletons packs by Kay Lousberg, [kaylousberg.com](https://www.kaylousberg.com)
- Stylized Nature MegaKit and the wolf by [Quaternius](https://quaternius.com)
- UI Pack Adventure by [Kenney](https://www.kenney.nl)
- Music and sounds: see `Assets/Eternius/Resources/Audio/LICENSES.txt`

Made for this game:

- Most hero, boss, monster, scenery and weapon models were made with [Tripo](https://www.tripo3d.ai) by the game's owner, who states that they own them under their plan.

Adobe Mixamo:

- Maria and Paladin are characters from [Mixamo](https://www.mixamo.com) (Adobe). Maw, Warrok, Ganfaul, the demon and the skeleton appear to come from there too. They are used in the game, but their files are not in this repository. They may be replaced later.

Still to be checked:

- `Assets/Eternius/Packs/World` has no licence file in the folder.
- Scanned rocks and props: the project's notes say Poly Haven (CC0), but there is no licence file with them.
- Where some of the animation clips on other models came from.

No licence is given for the game's own code, story or art.
