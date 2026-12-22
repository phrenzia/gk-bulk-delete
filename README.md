# GK Bulk Delete

A BepInEx 5 plugin for Graveyard Keeper: select several items in your inventory and delete them all at once. It also lets you destroy tools, which the game doesn't allow.

## How to use

| Action | What it does |
|---|---|
| **Shift + left-click** an item (inventory open, no bag open) | Selects it (red frame). Shift-click again to unselect. |
| **Destroy (N)** button under the inventory, or the **Delete** key | Asks once, with the game's own "Destroy ...?" dialog, then destroys every selected stack |
| **Cancel** | Unselects everything |

* Tools, weapons and armour can be destroyed, broken or not, with shift-click or from the right-click menu. That includes ones on your tool belt, which are marked "(equipped)" in the question.
* If it's your last tool of that kind, the question says so.
* Quest items the game won't let you throw out still can't be selected or destroyed.
* With a bag open, shift-click keeps its normal job (moving whole stacks), so selection only works with just your inventory open.
* Closing the inventory clears the selection.

## Settings

`BepInEx/config/gkbulkdelete.inventory.cfg` is created on first launch:

* `Confirm` (default on): ask before deleting.
* `DestroyTools` (default on): allow destroying tools, weapons and armour. Restart the game after changing it.
* `DeleteKey` (default `Delete`): key that deletes the selection.

## Building

Needs the .NET SDK. `dotnet build -c Release` copies the plugin into the game's `BepInEx/plugins/GKBulkDelete` folder (set `GameDir` if your game isn't in the default Steam folder).
