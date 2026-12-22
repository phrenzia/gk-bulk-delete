# GK Bulk Delete

A BepInEx 5 plugin for Graveyard Keeper: select several items in your inventory and delete them all at once.

## How to use

| Action | What it does |
|---|---|
| **Shift + left-click** an item (inventory open, no bag open) | Selects it (red frame). Shift-click again to unselect. |
| **Destroy (N)** button under the inventory, or the **Delete** key | Asks once, with the game's own "Destroy ...?" dialog, then destroys every selected stack |
| **Cancel** | Unselects everything |

* Uses the same removal as the game's own "Destroy" option, so the same rules apply: equipped items and items the game won't let you throw out (quest items) can't be selected.
* With a bag open, shift-click keeps its normal job (moving whole stacks), so selection only works with just your inventory open.
* Closing the inventory clears the selection.

## Settings

`BepInEx/config/gkbulkdelete.inventory.cfg` is created on first launch:

* `Confirm` (default on): ask before deleting.
* `DeleteKey` (default `Delete`): key that deletes the selection.

## Building

Needs the .NET SDK. `dotnet build -c Release` copies the plugin into the game's `BepInEx/plugins/GKBulkDelete` folder (set `GameDir` if your game isn't in the default Steam folder).
