# RollCall

[![GitHub Downloads (all assets, all releases)](https://img.shields.io/github/downloads/Valiice/RollCall/total?style=flat-square&color=blue)](https://github.com/Valiice/RollCall/releases)
[![GitHub Release](https://img.shields.io/github/v/release/Valiice/RollCall?include_prereleases&style=flat-square&color=green)](https://github.com/Valiice/RollCall/releases/latest)
[![GitHub License](https://img.shields.io/github/license/Valiice/RollCall?style=flat-square&color=orange)](LICENSE.md)
[![GitHub Issues](https://img.shields.io/github/issues/Valiice/RollCall?style=flat-square)](https://github.com/Valiice/RollCall/issues)
[![Download Latest Zip](https://img.shields.io/badge/Download-Latest%20Zip-blue?style=flat-square)](https://github.com/Valiice/RollCall/releases/latest/download/RollCall.zip)
[![Discord](https://img.shields.io/badge/Discord-Join-5865F2?style=flat-square&logo=discord&logoColor=white)](https://discord.gg/Kv8Z7fxRwy)

See who has not rolled on loot yet.

Loot sits in the chest until everyone has rolled or passed, or the 5 minute timer runs out. The game does not tell you who the group is waiting for. RollCall shows a small card next to the loot window with the timer for each item and the players who still have to roll or pass on it. When an item is awarded, it shows what everyone rolled.

## Installation

1. Add my custom plugin repository: [https://raw.githubusercontent.com/Valiice/DalamudPluginRepo/master/repo.json](https://github.com/Valiice/DalamudPluginRepo)
2. Search for **RollCall** in the Plugin Installer.
3. Install and Enable.

Not on the official repo. Alternatively, build with `dotnet build RollCall/RollCall.csproj -c Release` and load `RollCall/bin/Release/RollCall` as a dev plugin.

## Usage

There is nothing to set up. The card opens and closes by itself.

1. Open the loot window when a chest drops. The card appears next to it.
2. Each item shows its timer and, under it, everyone who has not rolled or passed yet. A name disappears the moment that player rolls or passes.
3. Roll or pass yourself. Your own Need or Greed number shows on the item right away.
4. During a duty the card closes together with the loot window. After the duty is complete it stays open while you wait on others, so you can see who is holding up the loot.

`/rollcall` shows or hides the card by hand. The x in the header hides it until the loot window opens again.

## Labels

Every player listed under an item gets a label that says how far along they are.

| Label | Meaning |
|-------|---------|
| `you` | You still have to roll or pass on this item. |
| `waiting` | Has not rolled or passed on anything in this chest. |
| `deciding` | Rolled or passed on another item in this chest, but not on this one yet. |
| `idle` | Let the full timer run out on an earlier item and has not touched this chest either. Probably away. |
| `unknown` | RollCall started after the item appeared, for example after a plugin reload, so it may have missed this player's roll or pass. |
| `all done` | Everyone has rolled or passed. The item is about to be awarded. |

The pill under the header counts how many different players the group is still waiting on.

In alliance raids the list starts with your own party. As soon as someone from another party rolls or passes on an item, that item shows the full alliance.

## Roll numbers

The game only announces other players' numbers at the moment an item is awarded. Until then RollCall can show that someone rolled or passed, but not what they rolled.

- Your own number shows as soon as you roll.
- When an item is awarded it stays on the card as "awarded", with every roll listed and the winner in green.
- After the duty is complete, awarded items keep the card open for 30 seconds. The time is a setting.
- During a duty, awarded items are only listed while the card is already open. A setting lets them open the card mid duty as well.
- An item that goes to someone without a roll being announced shows that player with "no roll". This happens when the timer runs out and nobody rolled.

## Settings

The cog in the header opens the settings.

| Setting | Default | Does |
|---------|---------|------|
| Debug trace | Off | Writes loot, rolls and party state to `trace.log` in the plugin's config folder, for troubleshooting. |
| Keep awarded items (seconds) | 30 | How long an awarded item and its rolls stay on the card. 0 turns it off. |
| Show awarded items during the duty | Off | Lets awarded items open the card mid duty, not only after the duty is complete. |
| Show Support and Discord buttons | On | Shows the Ko-fi and Discord buttons in the header. |

## Limitations

- Passes are not shown. A player who passed simply drops off the list.
- Two copies of the same item in one chest show as one line.
- A player who cannot roll at all, because they left the duty or are not eligible, can stay listed until the item is awarded.
- If you load the plugin while loot is already pending, players on those items show as `unknown`.
- The plugin reads the loot list straight from the game's memory, so a game patch can break it until the plugin is updated.

## Privacy

RollCall only reads what the game already sent to your client. Nothing is requested from the server and nothing leaves your machine.

## Help and support

Questions, bug reports and ideas are welcome on Discord: [join Vali's Plugins](https://discord.gg/Kv8Z7fxRwy).

The plugin is free and stays free. If you want to say thanks, you can [buy me a coffee on Ko-fi](https://ko-fi.com/valiice). A donation is only a thank-you and buys nothing extra.

## License & Copyright

Copyright © 2026 Valiice

RollCall is licensed under the GNU Affero General Public License v3.0; see [LICENSE](LICENSE.md) for details. You are free to use, modify, and redistribute the source code, provided derivative works keep the same license, credit this project with a link back to [https://github.com/Valiice/RollCall](https://github.com/Valiice/RollCall), and retain this copyright notice.
