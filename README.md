# Riding Prompts

A mod for [Horses of Hoofprint Bay](https://store.steampowered.com/app/3727090/) that shows you which key to press during a ride and when to press it. It also shows each horse's chance to finish a course before you pick one. You still do all the riding yourself.

![The jump hint during a cross-country ride](docs/jump.png)

## Install

1. Install [BepInEx for Horses of Hoofprint Bay](https://www.nexusmods.com/horsesofhoofprintbay/mods/24) and start the game once. This can take a few minutes the first time.
2. Close the game. In Steam, right-click it and choose **Manage > Browse local files**.
3. Create the folder `BepInEx/plugins/RidingPrompts` there and put [RidingPrompts.dll](https://github.com/glockyco/hoofprint-bay-riding-prompts/releases/latest) into it.
4. Start the game and pick a horse for a training. If you see "Finish chance" below the horses, the mod is running.

On Linux and Steam Deck, set the game's launch options to `WINEDLLOVERRIDES="winhttp=n,b" %command%`. In CrossOver, add `winhttp` under **Wine Configuration > Libraries** in the bottle with Steam.

To update, replace the DLL. To uninstall, delete the `RidingPrompts` folder. Neither touches your saves.

## Picking a horse

![Finish chance below a horse in the list](docs/horses.png)

The percentage is the chance that this horse finishes the course if you follow the hints. If something is likely to go wrong, the reason is next to it, such as "3 jumps too high" or "low confidence". You see the same line when you pick a course for a horse in the stable.

A competition also counts as finished if you knock down jumps or go over the time limit. You just get penalties.

Before the start, a card shows the expected time and how much strength the horse would need if it is too weak. You can still go back at that point.

![The card before a ride in the forest](docs/start.png)

## Riding

The big key at the bottom is the one to press next.

| Hint | What to do |
| --- | --- |
| Jump | Wait until the bar is full and the key says "Now!", then press. |
| Speed up / Slow down | Press right away, until the horse has the pace shown. "press 2x" means two presses. |
| Keep the pace (blue key) | Press to stop the horse from changing pace by itself. |
| Back up | Go back for a longer run-up or to get away from something scary. |
| Praise | Praise the horse to calm it down. |
| Select | Take the other path at the fork. |
| Let your horse rest | Stand still for the number of seconds shown. |
| Wait a moment | The horse has balked and won't react for about two seconds. |

At the top of the screen:

- Orange marks on the track bar are the jumps ahead. Red marks are jumps that went wrong.
- The strip below shows the next five seconds. Press when a mark reaches the horse.
- The yellow pointer above the strength bar is the strength you will have left at the finish. If it turns red, slow down.
- "Tight" means there is little time left before the limit, and "14 s over the limit" means you will probably miss it. "Risky" means the horse could refuse or get injured.
- A small key next to the confidence bar means that praising now raises confidence.

After the ride you get a list of failed jumps with the reason, for example "0.18 s too late".

In riding lessons, the button that corrects the student lights up.

## Settings

**F9** switches between all hints, jumps only and off. You can turn off single hints in the game's settings under **Riding Prompts**.

To use a different key, change `SwitchHelpKey` in `BepInEx/config/glockyco.hoofprintbay.ridingprompts.cfg`.

The mod is in German if your game is, otherwise in English.

## Development

You can build the mod without the game. `lib/` holds the names from the game's code that the compiler needs. Those files come from the game and are not covered by the MIT license.

```sh
nix develop
dotnet build RidingPrompts.csproj -c Release  # build
dotnet test tests                             # simulated rides on every course
dotnet build RidingPrompts.csproj -t:Deploy   # build and copy into the game
```

`Deploy` looks for the game in the CrossOver bottle `Steam`. Set `GamePath` in `Local.props` if yours is elsewhere.

`Planner` works out the best pace for every point of the course before the ride. `Guide` reads the plan from the horse's current position, and `HintChoice` picks the hint to show. If a hint is wrong, fix the planner's rules or costs. Don't add an exception where the hint is displayed.

### After a game update

Start the game once with BepInEx, then run `tools/update_references.sh GAME_FOLDER` and build. The build fails where the mod uses something that the update renamed or removed.

The riding rules in `src/Planning/RideRules.cs` and `src/Planning/Scare.cs` are copied from the game and can go out of date when it updates. To check, turn on "Save a log of each ride on this computer" in the settings, ride a few courses and look at the strength model error:

```sh
python3 tools/ride_report.py GAME_FOLDER/BepInEx/RidingPrompts
```

If fences were added or changed, read them again with `uv run --with UnityPy python tools/read_fences.py GAME_FOLDER`.

`tools/test_package.sh BEPINEX_ZIP` builds a zip for testers with BepInEx and the mod, and ride logs turned on.

### Releasing a version

1. Set `Version` in `RidingPrompts.csproj` and add a section for it to `CHANGELOG.md`.
2. Push a tag such as `v0.2.0`. GitHub builds the DLL and attaches it to a draft release.
3. Download that DLL and ride with it in the game, because the tests only simulate rides.
4. Publish the draft. After that, its files and tag can't be changed.

`gh attestation verify RidingPrompts.dll --repo glockyco/hoofprint-bay-riding-prompts` shows whether GitHub built a DLL from this repository.
