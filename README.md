# RollCall

A Dalamud plugin for FFXIV that shows who has not rolled on loot yet.

Loot sits until everyone eligible has rolled or passed, or the 5 minute timer runs out. RollCall shows the timer for each pending item and the players who have done neither.

## When it shows

- While the game's loot window is open.
- After the duty is complete, once you have rolled or passed on everything and loot is still pending.
- `/rollcall` shows or hides it by hand until the loot clears. The x in the header hides it until the loot window opens again.

## Labels

The game announces every roll and every pass to the players who share the loot. So anyone listed under an item has done neither yet.

| Label | Meaning |
|---|---|
| `idle` | Did nothing for the full timer of an earlier item and has not touched this chest. |
| `waiting` | Has not rolled or passed on anything in this chest. |
| `deciding` | Rolled or passed on another item in this chest, but not on this one yet. |
| `unknown` | RollCall started after the item appeared (plugin reload, reconnect), so it may have missed this player's roll or pass. |
| `you` | You still owe a roll or pass yourself. |

In alliance raids the list starts with your own party. If someone from another party acts on an item, that item switches to the full alliance.

## Roll numbers

Your own Need or Greed number shows on the item as soon as you roll. The game only announces everyone else's numbers when the item is awarded, so that is when RollCall can show them: the item stays on the card as "awarded" with each roll listed and the winner in green.

After the duty is complete, awarded items keep the card up for 30 seconds. During the duty they are only listed while the card is already open, and never open it themselves. An item that goes to someone without any roll being announced shows that player with "no roll".

## Limits

- Two copies of the same item in one chest show as one line.
- A player who cannot roll at all (left the duty, not eligible) can stay listed until the item resolves.

## Settings

The cog in the window header opens the settings. "Debug trace" writes loot, rolls and party state to `trace.log` in the plugin's config folder, for troubleshooting. It is off by default. "Hide Support button" removes the Ko-fi button from the header.

## Building

```
dotnet build -c Release
dotnet test
```
