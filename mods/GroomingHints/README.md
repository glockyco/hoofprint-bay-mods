# Grooming Hints

A mod for [Horses of Hoofprint Bay](https://store.steampowered.com/app/3727090/) that shows what is left to groom on each horse. You still do all the grooming yourself.

![The spots for each of the four tools light up on a mare and her foal](docs/tools.png)

## Install

1. Install [BepInEx for Horses of Hoofprint Bay](https://www.nexusmods.com/horsesofhoofprintbay/mods/24) and start the game once. This can take a few minutes the first time.
2. Close the game. In Steam, right-click it and choose **Manage > Browse local files**.
3. Create the folder `BepInEx/plugins/GroomingHints` there and put the newest [GroomingHints.dll](https://github.com/glockyco/hoofprint-bay-mods/releases?q=%22Grooming+Hints%22) into it.
4. Start the game, go to a horse in the stable and click **Groom**. If you see numbers or check marks on the tools, the mod is running.

On Linux and Steam Deck, set the game's launch options to `WINEDLLOVERRIDES="winhttp=n,b" %command%`. In CrossOver, add `winhttp` under **Wine Configuration > Libraries** in the bottle with Steam.

To update, replace the DLL. To uninstall, delete the `GroomingHints` folder. Neither touches your saves.

## Grooming a horse

Each tool shows how many spots it still has to clean, then a check mark.

Click the eye below the tools to see where the spots are. The spots for the tool in your hand light up on the horse. This stays on for all horses until you click the eye again.

Use the rubber comb before the soft brush. The rubber comb leaves rough fur behind, even on clean spots, and the soft brush smooths it. Rough fur is hard to see on light horses.

## Finding horses that need grooming

- In the stable, the **Groom** button shows an exclamation mark until the horse is done.
- In the yard, a small brush floats above each horse that needs grooming.
- The horse overview has a column for grooming. Click its brush to sort by it.

![The horse overview with the column for grooming](docs/overview.png)

A mare's signs in the stable and in the yard include her foal.

## Settings

You can change or turn off each of these in the game's settings under **Grooming Hints**. The tools can also show only the check marks.

The mod is in German if your game is, otherwise in English.
