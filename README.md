# Vampire Disco

Top-down 2D roguelike / bullet hell set in a disco club, made in Unity for the NAVPH course at FIIT STU.
Dance your way through waves of enemies, collect weapons and passive items, combine them into evolutions and beat the bosses.

## Controls

| Action | Keyboard | Gamepad |
| --- | --- | --- |
| Move | WASD | Left or right stick |
| Combo | Arrow keys | Face buttons |
| Pause | Esc | |
| Confirm / pick | Enter, Space | |

Weapons fire automatically. Arrow combos trigger the stronger critical attack of a weapon.

## Running the game

Unzip a Windows build and start `Vampire Disco.exe`.

## Working on the project

- Unity 6000.6.7f1 (see `ProjectSettings/ProjectVersion.txt`).
- Open the repository folder in Unity Hub. The first import takes a few minutes.
- The release player starts in `Assets/Scenes/main-menu-test.unity` and loads `Assets/Scenes/SemiFinal.unity`.
- Builds: `Tools > Build` in the editor, or from the command line:
  `Unity -batchmode -nographics -quit -projectPath . -executeMethod BuildScript.Windows`.
  Output goes to `Builds/<platform>/`.
- `scripts/bundle.sh` packs the submission zip, see the header of the script.

The game design document is in `docs/`.

## Team

Jakub Bordáš, Patrik Boržík, Marek Šebesta, Alžbeta Žiarovská
