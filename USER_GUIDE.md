# Death Workshop user guide

## Set up the editor

1. [Manually back up the entire Saves folder](README.md#manually-back-up-all-saves-first) (Highly recommended).
2. Extract the Windows distribution and open **DeathWorkshop.exe**.
3. Confirm your game installation. If it was missed, choose **Browse game folder** and select the folder containing **Death Must Die.exe**.
4. Select the save profile you want to edit. Use **Browse save folder** or **Choose save file** when needed. **Game and saves** lets you rescan or switch profiles later.

## Create and edit items

* **Create an item.** Select **Generate item**, choose a base, then set its rarity and tier. Choose a backpack or stash location with enough free space for the number of copies you want.
* **Edit an existing item.** Choose an inventory location from the resizable **Locations** panel, check the **Class** column if needed, and double-click an item. Use **Compare with original** to review the changes. Some unique items use fixed templates. Where offered, **Duplicate / template** and **Use editable base** let you customize an ordinary copy.
* **Add modifiers.** Open **Add modifiers**, filter by category or keyword, and use **Hide already added** or **Hide no-effect** when needed. Catalog entries show right-aligned **✓ Added**, **Debuff**, and **No effect** badges so you can tell which modifiers are already on the item, apply negative effects, or have no active gameplay effect. Enter a **Desired bonus** where supported, check the always-visible allowed range, preview, and any `ⓘ` info badges, then choose **Add modifier**.
* **Edit or remove current modifiers.** Open **Current modifiers** (showing the active count on the tab), select a modifier on the item, adjust its value, and choose **Update modifier** to apply your change (or **Remove modifier** / **Reset modifier**).
* **Use advanced options.** Expand **Advanced modifier settings** to access **Edit by** (gameplay bonus, target dodge chance, or stored level where supported), **Round up to reach target**, **Enhanced** (controls tooltip highlighting for eligible modifiers), and **Allow experimental values** (extends editor ceilings for eligible modifiers for the current session only). Each option includes an inline `ⓘ` help badge. Save and numerical checks still apply, and high values or combinations can affect performance or stability.
* **Reuse a draft.** Use **Save preset** to export a reusable item and **Open preset** to load one. Presets need a compatible game build.

## Apply changes and recover a save

Creating or editing an item stages a draft. To write it to the game save, close the game, wait for Steam Cloud to finish syncing if enabled and choose **Review \& apply**. The editor checks that the selected save has not changed and makes a backup before writing.

To recover a slot, close the game and open **Backups**. Choose the correct snapshot and profile, then use **Restore slot**. Open the game to verify the restored profile. Keep your independent backup and check carefully if Steam Cloud offers competing save copies.

## Troubleshooting

|Problem|What to do|
|-|-|
|Game not detected or unsupported|Check the selected folder and game build against the [compatibility information](README.md#before-you-use-it). Stop editing if the installed build is unsupported.|
|No active profile found|Create a profile in the game if needed, close it, then rescan the Saves folder.|
|Save changed on disk|Reload it after the game closes and cloud synchronization completes, then review your edits again.|
|Destination full|Choose a backpack or stash page with free space.|
|Desired bonus unavailable|Check the closest supported result in the preview or select a different item tier.|
|Access denied or disk full|Check permissions and available space for the save and its backup.|



