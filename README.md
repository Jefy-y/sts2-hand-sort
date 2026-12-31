# Hand Sort

Choose how your cards line up in **Slay the Spire 2**. Combine up to four sort rules, or switch back to the game's original hand order with one click.

![Hand Sort with Keywords first and ascending Energy cost second.](docs/hand-sort-menu.png)

*In this hand, Innate and Retain come first. The four cards in **Other cards** are sorted by energy cost. Unplayable comes last.*

## Install

Requires Slay the Spire 2 **0.111.1 or later**. The same ZIP works on stable 0.111.1 and beta 0.115.0.

**Steam Workshop** — [Subscribe to Hand Sort](https://steamcommunity.com/sharedfiles/filedetails/?id=3865824479) for automatic updates. If you previously installed the ZIP, move the manual copy out of `mods` before launching the game.

**Manual install**

1. Quit the game. Download the [**portable ZIP** from the latest release](https://github.com/Jefy-y/sts2-hand-sort/releases/latest) and extract it.
2. In Steam, right-click **Slay the Spire 2** and choose **Manage → Browse local files**.
   On macOS, right-click `SlayTheSpire2.app`, choose **Show Package Contents**, then open `Contents/MacOS`.
3. Copy the extracted `HandSort` folder into `mods` beside the game executable. Create `mods` if needed.
4. Launch the game, enable **Hand Sort** in the mod menu and restart if prompted.

## Sort your hand

Above **End Turn**, click **Sort off** to start sorting. Click the green **Sort on** button to restore the original order.

The button next to it shows the first rule and how many more are active. **↑ Energy +1** means lowest cost first, with one more rule to break ties. Click it to open **Sort by**.

- **+** adds a rule. **×** removes it. Keep at least one rule, or turn sorting off.
- Drag a six-dot handle to change the order, or click the handle and then the destination row. With a handle focused, press **↑** or **↓** on the keyboard to move it.
- Click the arrow on a rule to reverse just that rule.

Rules run **from top to bottom**. For example, with **Energy cost** alone, a 1-cost Defend drawn before a 1-cost Strike stays first. Add **Card type** underneath and Strike comes first among the 1-cost cards. If every rule ties, cards keep the game's original order in either direction.

| Rule | Order |
| --- | --- |
| **Energy cost ↑** | Current cost, lowest first. Stars don't count. |
| **Card type ↑** | Attack → Skill → Power → Status → Curse → Quest |
| **Rarity ↑** | Basic → Common → Uncommon → Rare → Ancient → Status → Curse → Event → Quest → Token |
| **Keywords** | Your order in the [keyword editor](docs/hand-sort.png) |

In either direction, **X** follows numbered costs, then cards without an energy cost. Unlisted types and rarities come last.

### Keyword order

The **Keywords** rule starts with **Other cards → Unplayable**. Click the pencil to edit the order. New groups go just before **Other cards**, so adding **Retain** gives you **Retain → Other cards → Unplayable**.

Each card goes into **the first matching named group**. You can move **Other cards** anywhere. It takes only the cards that match none of the active groups.

The editor shows a count for each group. With sorting on, labels above the cards show where each one belongs until you leave the editor. **Retain** includes Steady cards. Temporary Retain and Sly count while active.

Put **Keywords** first to group the whole hand. Put it below another rule to group only ties. Remove it to ignore keywords and keep your group order for later.

### During combat

New cards move straight to their sorted slots. **Number keys follow the visible slots**, so a draw or discount can change a card's number.

To avoid picking the wrong card, check **Block play while sorting** in the sort menu. It's off by default and only applies with sorting on.

- The game ignores new picks during draws and reshuffles, and while cards move into their slots after a play, discard or other hand change. If Energy cost is anywhere in your list, it also waits for rolling costs to appear.
- If you're holding a card when a draw or reorder starts, it goes straight back to your hand without spending energy. Pick it again when the hand settles.
- Card selection prompts, automatic plays and queued actions still work normally.

Sorting changes your local view. Turning it off shows the game's current hand, including any draws, discards and transformations. Other players can play without the mod.

<details>
<summary>Controller shortcuts</summary>

| Action | Input |
| --- | --- |
| Reach the buttons from a card | **Down** |
| Switch buttons | **Left** or **Right** |
| Activate a button | **Select** |
| Move between rows | **Up** or **Down** |
| Reach the arrow, pencil or × on a row | **Left** or **Right** |
| Move a rule or group | **Select** its handle, move to the destination row, then **Select** again |
| Cancel a move, go back or close the menu | **Cancel** |
| Return from the buttons to the hand | **Up** or **Cancel** |

</details>

<details>
<summary>Settings and troubleshooting</summary>

**What gets saved?** The first fight starts with sorting off, **Card type** selected and ascending order. Your rules, directions, keyword order, sort state and **Block play while sorting** setting carry across local profiles, runs and restarts. If the settings file can't be written, your choices last until you quit.

**How do I change the language?** The controls follow your game language immediately, with English as the fallback.

**Why are the buttons disabled?** They lock during targeting, card selection and queued plays.

**Why hasn't a card moved yet?** With Energy cost in the list, Hand Sort waits for a rolling energy cost to settle before moving the card.

**Why is the mod missing?** Check that `mods/HandSort/` contains `HandSort.dll` and `HandSort.json` directly.

**How do I reset or uninstall?** Quit the game. To reset all settings, delete `HandSort.cfg` from the game's user data folder (`user://`). To uninstall, remove `mods/HandSort/`.

</details>

<details>
<summary>Build, test and release</summary>

Use the .NET 10 SDK and a local Steam install. For a custom install, set `GameDir` to the folder containing `sts2.dll`. Run these commands from the project root.

```sh
dotnet build -c Release
dotnet run --project tests/Unit -c Release --no-build
dotnet run --project tests/Integration -c Release --no-build
dotnet build src -c Release --no-restore -t:PackageMod
```

The integration tests run in an isolated game instance with mock saves. They check combat, animations, controls, every language in the installed game and settings after a restart. Set `HAND_SORT_VERBOSE=1` for full engine output.

The portable ZIP in `dist/` contains only the mod DLL and manifest.

- **Test build** — Run the [release workflow](.github/workflows/release.yml) manually to build a ZIP without publishing.
- **Publish** — The repository owner pushes a new tag matching the manifest version (e.g. `0.1.0`, without a `v`) on a commit reachable from the default branch.

</details>
