# Riding Prompts

Riding Prompts is a mod for [Horses of Hoofprint Bay](https://store.steampowered.com/app/3727090/) that shows which key to press while you ride, and when. It also helps you save your horse's strength and tells you before a ride whether the horse is up to it.

The mod only shows hints. You still press every key yourself.

## Install

1. Install [BepInEx for Horses of Hoofprint Bay](https://www.nexusmods.com/horsesofhoofprintbay/mods/24) and start the game once.
2. Close the game and copy `RidingPrompts.dll` into `BepInEx/plugins/RidingPrompts` in the game's folder.

To remove the mod, delete that folder. Your saves stay as they are.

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
| Speed up, Slow down | Change to the pace shown. The line below says why, such as "save strength". |
| Back up | Move back to get a run-up, or to get away from something scary. |
| Praise | Praise the horse to calm it or to raise its confidence. |
| Select | Switch to the other path at a fork. It appears only when that path is easier or faster for your horse. |

The strip at the top left shows what comes next, such as "Next: Canter, Jump x3". "x3" means three jumps in a row.

The hints show your own key settings.

The yellow pointer above the strength bar shows how much strength is left at the finish if you keep your pace. It turns red when you need to slow down, because the horse would run out of strength. "On track", "tight" and "too slow" compare your ride with the time limit. "Risky" means that the horse may get injured or refuse.

### After the ride

A tip tells you how many of your jumps came too early or too late.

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

Set `RideLog = true` in the settings to save every ride to `BepInEx/RidingPrompts` with the strength and time the planner expected. Compare them after a game update, because the rules in `src/PaceModel.cs`, `src/JumpLimits.cs` and `src/Fright.cs` are copied from the game's code.
