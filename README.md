# Death Must Die Save Editor

**Death Workshop 1.0.3** is a standalone item, gold, and achievement save editor for **Death Must Die** on Windows (executable: `DeathWorkshop.exe`).

## Before you use it

- **Unofficial tool.** Death Workshop is an independently developed third-party application. It has no affiliation with, endorsement from, sponsorship by, or support from Realm Archive or the developers of Death Must Die.
- **Compatibility.** Built and tested for the English-language Steam edition of **Death Must Die 0.8.8a** on **Windows** (Steam build **21650210**). Other operating systems, languages, storefronts, and game versions are not supported. Future game updates may break compatibility.
- **AI-assisted development.** Artificial intelligence substantially assisted with development, debugging, testing, and documentation. Undiscovered bugs or errors may remain.
- **Personal project.** This started as a personal project and is shared for other players who may find it useful. There are currently no plans for active maintenance, bug fixes, new features, compatibility updates, or ongoing support.

## Back up your saves first

**Make your own copy of your entire Saves folder before editing anything.** Death Workshop makes an automatic backup every time it saves, but keeping a separate manual copy is the safest protection.

Paste this path into the Windows File Explorer address bar to open your save folder:

```text
%USERPROFILE%\AppData\LocalLow\Realm Archive\Death Must Die\Saves
```

1. Completely close **Death Must Die** and wait for Steam Cloud to finish syncing (if enabled).
2. Copy the entire **Saves** folder to a separate safe location (such as your Desktop or Documents folder).
3. Open your copy to confirm the save files are there before you start editing.

Always keep the game closed while saving changes. If Steam Cloud ever reports a save conflict, check carefully which copy you want to keep before choosing.

## Download & get started

1. Download **DeathWorkshop-1.0.3-Windows.zip** from the repository's **Releases** page.
2. Extract **all files** into one folder (keep `DeathWorkshop.exe`, `DeathWorkshop.exe.config`, and `Newtonsoft.Json.dll` side by side).
3. Double-click **DeathWorkshop.exe** to launch. Because the app is not digitally signed, Windows SmartScreen may show a warning on first launch — click **More info** → **Run anyway** if you downloaded it from this repository's **Releases** page.

Death Workshop requires **.NET Framework 4.8** (already included with Windows 10 and 11) and the supported Steam installation of Death Must Die. It runs completely offline with no account, installation wizard, or coding tools required.

## How to use it

### 1. Choose your game & save slot
When you first open Death Workshop, it looks for your Steam installation and save slots automatically. Pick the save slot you want to edit and click **Open profile**. You can switch save slots or browse for folders manually anytime with **Game & saves…**.

### 2. Create or edit items
- **Create a new item:** Click **Generate item…**, pick an item base, rarity, and tier, click **Choose destination…**, pick an open backpack or stash location, and click **Add to inventory draft**.
- **Edit an existing item:** Pick a location from the **Locations** panel on the left, double-click any item (or click **Edit item…**), adjust its stats, and click **Save item changes**.
- **Customize a fixed unique item:** True unique items use fixed game templates and cannot be edited directly. Where a compatible base exists, click **Create editable copy…** when viewing the unique (or use **Duplicate / template…** and click **Use editable base**) to start a customizable copy, then place it with **Choose destination…** → **Add to inventory draft**.
- **Add or edit modifiers:** Use **Add modifiers** to search and filter effects. Badges show which modifiers are already **✓ Added**, apply a **Debuff**, are **Duplicate** table entries, or have **No effect** in this game version (no-effect and duplicate entries are hidden by default and can be shown by unchecking **Hide no-effect & duplicates**). Hover any `ⓘ` icon for plain-English tips, check the live preview, and click **Add modifier**. Switch to **Current modifiers** to adjust (**Update modifier**) or remove bonuses already on the item.
- **Optional experimental values:** Check **Advanced modifier settings** to adjust rounding, tooltip highlighting, or turn on **Allow experimental values** for higher limits during the current session (this resets to off whenever you reopen Death Workshop).
- **Reuse builds as presets:** Use **Save preset…** inside the item editor to export an item build, and **Open preset…** on the main screen to load it again later.

### 3. Edit Gold & achievements
Click **Gold & achievements…** on the main toolbar to edit your profile's gold or unlock/lock achievements:
- **Gold:** Enter the amount you want (or turn on session-only experimental values for a higher cap).
- **Achievements:** Search or filter by category/status and check or uncheck any achievement, or use **Unlock all** and **Revert achievements**.
- Click **Apply to draft** to keep your Gold and achievement edits in your draft.
- **Important Steam note:** **Unlocking** an achievement here will automatically sync and unlock it on Steam the next time you load this save while connected to Steam. **Unchecking** an achievement only updates your local save (resetting progress to `0` for score-based achievements and removing any linked Lobby trophy) — it will **not** remove achievements that are already unlocked on Steam.

### 4. Save changes & restore backups
- **Save your draft:** All item, gold, and achievement edits stay in a draft until you save. Close **Death Must Die**, click **Review & save…**, check the color-coded summary of what will change, and click **Back up & save**.
- **Restore a backup:** Death Workshop saves a verified backup before every write. To undo a change, close the game, click **Backups…**, select the snapshot and save slot you want, and click **Restore slot…**.

## Testing & limitations

I have personally tested Death Workshop on my own existing save with the supported Windows Steam installation, including completing multiple Act 3 runs using edited items without issue. Adding a very large number of modifiers can cause item text to extend off screen in-game, though the item still works when equipped. Sustained gameplay with extreme values or unusual modifier combinations has limited testing and may cause unexpected gameplay behavior, instability, or poor performance. Item previews show an item's own contribution; final in-game stats can still depend on your character, other gear, and active effects.

## Quick troubleshooting

| Issue | What to try |
|---|---|
| Game not found or unsupported | Open **Game & saves…** and select the folder containing `Death Must Die.exe`. If your game updated past **0.8.8a** (build **21650210**), stop editing so your save stays safe. |
| No save profile appears | Start the game once to create a save slot, close it completely, then click **Reload** or rescan in **Game & saves…**. |
| Save changed on disk | Close Death Must Die, wait for Steam Cloud to finish syncing, click **Reload**, and reapply your edits. |
| Backpack or stash is full | Pick a different backpack or stash page with free slots when choosing a destination. |
| Desired bonus is not available | Check the allowed range and closest previewed result, or try a different item tier. |
| Permission error or disk full | Make sure the game is closed, check free disk space, and confirm Windows lets you write to your Saves folder. |

## License & more info

Death Workshop is licensed under the [MIT License](LICENSE). Third-party notices are included in [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt). The application reads game data directly from your local installation.

For version history, see `docs/CHANGELOG.md` in the repository. If you want to compile or package Death Workshop from source, see `docs/BUILDING.md`.
