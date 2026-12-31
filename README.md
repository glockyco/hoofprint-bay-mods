# Mods for Horses of Hoofprint Bay

Mods that help you play [Horses of Hoofprint Bay](https://store.steampowered.com/app/3727090/). They need [BepInEx for the game](https://www.nexusmods.com/horsesofhoofprintbay/mods/24), and you can use them alone or together.

| Mod | What it does | Download |
| --- | --- | --- |
| [Riding Prompts](mods/RidingPrompts/README.md) | Shows which key to press during a ride, and when. Shows each horse's chance to finish a course. | [Nexus Mods](https://www.nexusmods.com/horsesofhoofprintbay/mods/120), [GitHub](https://github.com/glockyco/hoofprint-bay-mods/releases?q=%22Riding+Prompts%22) |
| [Grooming Hints](mods/GroomingHints/README.md) | Shows what is left to groom on each horse, and with which tool. | [Nexus Mods](https://www.nexusmods.com/horsesofhoofprintbay/mods/122), [GitHub](https://github.com/glockyco/hoofprint-bay-mods/releases?q=%22Grooming+Hints%22) |

If something is wrong or missing, [open an issue](https://github.com/glockyco/hoofprint-bay-mods/issues) and name the mod.

## Development

- `mods/` has a folder for each mod with its code, tests, README and changelog.
- `shared/` holds the build settings of all mods and the code that they share. It is built into each mod, so that every mod stays a single DLL.
- `lib/` holds the names from the game's code that the compiler needs, so that you can build without the game. Those files come from the game and are not covered by the MIT license.

```sh
nix develop
cd mods/RidingPrompts
dotnet build -c Release    # build
dotnet test tests          # test
dotnet build -t:Deploy     # build and copy into the game
```

`Deploy` looks for the game in the CrossOver bottle `Steam`. Set `GamePath` in `Local.props` beside this file if yours is elsewhere.

### After a game update

Start the game once with BepInEx, then run `tools/update_references.sh GAME_FOLDER` and build every mod. The build fails where a mod uses something that the update renamed or removed. [Riding Prompts](mods/RidingPrompts/README.md#after-a-game-update) also copies rules from the game that you have to check.

### Releasing a mod

Each mod has its own version and releases.

1. Set `Version` in the mod's `.csproj` and add a section for it to the mod's `CHANGELOG.md`.
2. Push a tag with the mod's name and version, such as `grooming-hints-v0.1.0`. GitHub builds the DLL and attaches it to a draft release.
3. Download that DLL and try it in the game.
4. Publish the draft. After that, its files and tag can't be changed. GitHub then uploads the same DLL and the changelog to the mod's page on Nexus Mods.

If the upload fails, repeat it with `gh workflow run nexus.yml --ref TAG`. Look at the mod's page first, because a repeat adds the file again if only the changelog was missing. The key for Nexus Mods is the secret `NEXUSMODS_API_KEY` of the environment `nexus`.

A new mod needs its page and first file on Nexus Mods made by hand. Then put the "File ID" and "Unique Mod ID" from "Advanced" on the page's Files tab into the mod's `nexus.json`.

`gh attestation verify RidingPrompts.dll --owner glockyco` shows whether GitHub built a DLL from this code. It names the owner because the first releases of Riding Prompts carry the project's old name.
