# Death Workshop

Death Workshop **1.0.1** is a standalone item generator and inventory editor for **Death Must Die**.

## Before you use it

- **Unofficial tool.** Death Workshop is an independently developed third-party application. It has no affiliation with, endorsement from, sponsorship by or support from Realm Archive or the developers of Death Must Die.
- **Compatibility.** Developed and tested for the English-language Steam edition of **Death Must Die 0.8.8a** on **Windows**, Steam build **21650210**. Compatibility with other operating systems, languages, storefronts and game versions is unverified. Future game updates may break compatibility.
- **AI-assisted development.** Artificial intelligence substantially assisted with reverse engineering, programming, debugging, testing and documentation. Undiscovered bugs and implementation errors may remain.
- **Maintenance and support.** This began as a personal project and is being shared for other players who may find it useful. There are currently no plans for active maintenance, bug fixes, new features, compatibility updates or ongoing support.

## Manually back up all saves first

**Make an independent backup of your entire Saves folder before using Death Workshop.** Built-in backup and restoration are additional safeguards. Keep your manual copy in a separate location.

The default Windows save location is below. You can paste this path directly into the Windows File Explorer address bar.

~~~text
%USERPROFILE%\AppData\LocalLow\Realm Archive\Death Must Die\Saves
~~~

1. Completely close Death Must Die. If you use Steam Cloud, wait for it to finish syncing.
2. Copy the **entire Saves folder** to a separate safe location outside the game's save directory.
3. Open your backup and verify that its files and subfolders match the original before editing any items.

Keep the game closed while applying changes. If Steam Cloud reports a conflict, check which copy you want to keep before resolving it.

## Features

- Create custom items or edit existing equipment in a dark-themed workspace with class and location browsing.
- Search for modifiers with status badges and filters, enter desired bonuses, inspect `ⓘ` mechanics notes and preview the actual item contribution.
- Customize supported values, rounding and optional experimental ceilings in advanced modifier settings, and reuse item builds as presets.
- Send new items to free backpack or stash slots, and recover a saved profile from an editor backup.
- Find the game and save profiles automatically or choose folders manually.

## Download and install

Once the release is published, download **DeathWorkshop-1.0.1-Windows.zip** from the repository’s **Releases** tab. Extract the entire archive and open **DeathWorkshop.exe**. Keep the DLL and configuration file beside it.

Death Workshop requires **.NET Framework 4.8** and the supported game installation. The editor runs locally and needs no developer tools, Death Workshop account or internet connection.

## Create or edit an item

1. Select your game installation and save profile.
2. Choose **Generate item** and pick an item base. Search for a modifier such as **Attack Damage**, enter a desired bonus, then review the preview and choose **Add modifier**.
3. Choose a backpack or stash destination with free space. To edit an existing item, double-click it in the inventory list and change its modifiers.
4. With the game closed, choose **Review & apply** to check and write your staged changes. The editor makes a backup before writing.

See the [user guide](USER_GUIDE.md) for advanced editing, presets, recovery and troubleshooting.

## Testing and limitations

I have personally tested this on my existing save with the supported Windows Steam installation, as well as completing multiple runs on Act 3 while using the edited items without any issue. Adding many modifiers may cause text to go off screen in game, but the item still functions as expected when equipped. Sustained combat with extreme values or interacting effects has limited coverage. Unusual or excessively powerful combinations can cause unexpected gameplay behaviour, instability or poor performance. A preview shows an item's contribution. The final effect can depend on the character, other equipment or the situation.

## Source and licensing

See the [build instructions](BUILDING.md) to compile and package the application. Death Workshop is licensed under the [MIT License](LICENSE). Third-party dependencies retain their respective licenses. See [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt) for additional information. The application reads game data from your installation.