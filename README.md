# Riding Prompts

Riding Prompts is a mod for [Horses of Hoofprint Bay](https://store.steampowered.com/app/3727090/) that shows which key to press while you ride, and when. It also helps you save your horse's strength and tells you before a ride whether the horse is up to it.

The mod only shows hints. You still press every key yourself.

## Install

1. Install [BepInEx for Horses of Hoofprint Bay](https://www.nexusmods.com/horsesofhoofprintbay/mods/24) and start the game once. The first start can take a few minutes.
2. Close the game. In Steam, right-click the game and choose **Manage > Browse local files**.
3. In that folder, create `BepInEx/plugins/RidingPrompts` and copy `RidingPrompts.dll` into it.
4. Start the game. The mod works when each horse shows its "Finish chance" in the list for a training or trail ride.

On a Steam Deck or Linux, BepInEx needs `WINEDLLOVERRIDES="winhttp=n,b" %command%` in the game's launch options. In CrossOver, add `winhttp` under **Wine Configuration > Libraries** in the bottle that has Steam.

To update the mod, replace `RidingPrompts.dll`. To remove it, delete the folder `BepInEx/plugins/RidingPrompts`. Your saves stay as they are.

## Use

Press **F8** during a ride to switch between full help, jumps only and off.

### Choosing a horse and a course

When you pick a horse for a training, trail ride or competition, each horse in the list shows its chance to finish that course. When you pick a course for a horse in the stable, each course shows the chance for that horse. The line also names the main problem: too little strength, jumps that are too high, too slow for the time limit, overworked or low confidence. In a competition, high jumps and a slow ride cost penalties but the ride still counts as finished.

The chance covers what is down to luck, such as an overworked horse getting injured or a horse with low confidence refusing. It assumes that you ride well.

### Before the start

A card shows the same line, the best time your horse can reach and the time limit. You can still go back and choose another horse or course.

### During the ride

| Hint | What to do |
| --- | --- |
| Jump | Press the key when the bar is full and the key turns orange. |
| Speed up, Slow down | Change to the pace shown. The line below says why, such as "save strength". "2x" means that your horse needs two presses, because it has little confidence. |
| Keep the pace, with a blue key | Press the key to stop your horse from changing pace by itself. |
| Back up | Move back to get a run-up, or to get away from something scary. |
| Praise | Praise the horse to calm it or to raise its confidence. |
| Select | Switch to the other path at a fork. It appears only when that path is easier or faster for your horse. |

Orange marks on the track bar at the top show every jump that is still ahead. The strip below it shows the next five seconds: each mark moves towards the horse and reaches it when you have to press the jump key. The keys on the strip do the same for changes of pace, with the new pace below them.

The hints show your own key settings.

The yellow pointer above the strength bar shows how much strength is left at the finish if you keep your pace. It turns red when you need to slow down, because the horse would run out of strength. "Tight" and "too slow" at the top right warn you about the time limit. "Risky" means that the horse may get injured or refuse.

### After the ride

Jumps that went wrong stay on the track bar as red marks. A list tells you the reason for each, such as "0.18 s too late" or "too little strength". After a ride without mistakes, a tip tells you if some of your jumps came too early or too late.

### Riding lessons

The button that corrects the student lights up.

## Settings

Start the game once with the mod, then edit `BepInEx/config/glockyco.hoofprintbay.ridingprompts.cfg`. You can turn off each kind of hint, choose the help level and change the F8 key.

The names of paces and actions appear in the language of the game. The mod's own words are in German when the game is, and in English otherwise.

## Development

You need the game with BepInEx, started once so that it creates `BepInEx/interop`. The build looks for the game in the CrossOver bottle `Steam`. Set `GamePath` in `Local.props` if yours is elsewhere.

```sh
nix develop
dotnet build RidingPrompts.csproj -t:Deploy   # build and copy into the game
dotnet test tests                             # simulate rides with the pace planner
```

### Learn from rides

With `RideLog = true` in the settings, the mod saves each ride to `BepInEx/RidingPrompts`: the hints, the riding keys and when they were pressed, the jumps, the mistakes, and the strength and time the planner expected. Sum the files up with:

```sh
python3 tools/ride_report.py FOLDER
```

After a game update, look for a large strength model error there, because the rules in `src/PaceModel.cs`, `src/JumpLimits.cs` and `src/Fright.cs` are copied from the game's code.

To let someone else test the mod, `tools/test_package.sh BEPINEX_ZIP` packs a zip with BepInEx, the mod, the ride log switched on and the instructions from `packaging/`.
