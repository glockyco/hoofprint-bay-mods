---
name: game-update
description: Bring the mods in this repository to a new version of Horses of Hoofprint Bay, from saving the old build to the release on GitHub and Nexus Mods. Use when Steam has updated the game.
---

# Update the mods to a new version of Horses of Hoofprint Bay

Read the common rules first: `skill://game-update-steps`. If your agent can't open that address, read [the same file on GitHub](https://github.com/glockyco/omp-agent-setup/blob/main/plugin/skills/game-update-steps/SKILL.md). If you can read neither, the steps below are enough. Ask the maintainer before you publish anything.

Run the commands at the repository root unless a step names another folder. `GAME_FOLDER` is the folder of the game with BepInEx.

## 1. Keep the old version and install the new one

1. Before Steam updates the game, run `diffodil keep`. It saves the code of the installed build on this computer. If the command is missing, install it from [diffodil.glockyco.com](https://diffodil.glockyco.com).
2. Build both mods with `dotnet build -c Release` in `mods/RidingPrompts` and `mods/GroomingHints`. Do this before step 3 changes `lib/`, so that the next step can name what the update breaks in them.
3. Update the game in Steam and run `diffodil keep` again.

## 2. List what changed

Run `diffodil check`. It lists the changed members with the mod code, comments and texts that use or name them. `diffodil guide` explains the output.

- The game is compiled with IL2CPP, so Diffodil can't always say for certain that a method changed. Treat those lines as leads.
- Read the changes without a link too, with `diffodil show --not-linked`. Look for new kinds of obstacles, grooming tools and riding rules.

There is no exported data to compare.

## 3. Read the game's data again

1. Start the game once with BepInEx. It then writes the files that the next command reads.
2. Run `tools/update_references.sh GAME_FOLDER`. It replaces the names in `lib/` that the mods are compiled against.
3. Read the fences again and compare `mods/RidingPrompts/src/Planning/Fences.tsv` with the old version. [The README of Riding Prompts](../../../mods/RidingPrompts/README.md#after-a-game-update) has the command.

## 4. Fix what is affected and look for new things

- Build both mods. The build fails where a mod uses something that the update renamed or removed.
- A mod can build and still be wrong, because Riding Prompts has copies of the game's riding rules in `RideRules.cs` and `Scare.cs` in `mods/RidingPrompts/src/Planning`. Compare them with the changed methods.
- Check the READMEs of both mods for texts that are no longer true.
- Mark each change with `diffodil done <name> --note "<what you did>"` and commit `diffodil.done.json`.

## 5. Check the result

1. Run `dotnet test tests` in the folder of each mod.
2. Riding Prompts: ride a few courses in the game with the log turned on and look at the error of the strength model, as [its README](../../../mods/RidingPrompts/README.md#after-a-game-update) describes.
3. Grooming Hints: groom a horse with all four tools, and a mare with her foal. Check the numbers on the tools, the lights on the spots, the sign on the **Groom** button, the brush in the yard and the column in the horse overview.
4. Open the settings of both mods in the game.

## 6. Show one card

Put the changes of the game that affect a mod, the new changelog of each mod, and what you couldn't test on the card. Say which mods get a release on GitHub and Nexus Mods. Ask for both in one question. If no mod needs a change, say that both mods work with the new version, and release nothing.

## 7. Publish and say that it is up to date

1. Release each changed mod as [the README](../../../README.md#releasing-a-mod) describes. Name the game's version in the changelog.
2. Publish the draft of Grooming Hints with `gh release edit TAG --draft=false --latest=false`. Older links to the latest release have to keep leading to Riding Prompts.
3. Look at the mod's page on Nexus Mods and check the new file and the changelog there.
