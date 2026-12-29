# Hand Sort

Sort your hand in **Slay the Spire 2** by card type or energy cost. Switch back to the game's original order with one click.

![Six cards sorted by energy from 0 to 3. Above End Turn, the green Sort on button sits beside the open Type and Energy menu.](docs/hand-sort.png)

*Strike and Defend both cost 1 energy. Strike comes first because Attacks come before Skills.*

## Install

Requires Slay the Spire 2 **0.111.1 or later**. The same ZIP works on stable 0.111.1 and beta 0.115.0.

1. Quit the game. Download the **portable ZIP** from Releases and extract it.
2. In Steam, right-click **Slay the Spire 2** and choose **Manage → Browse local files**.
   On macOS, right-click `SlayTheSpire2.app`, choose **Show Package Contents**, then open `Contents/MacOS`.
3. Copy the extracted `HandSort` folder into `mods` beside the game executable. Create `mods` if needed.
4. Launch the game, enable **Hand Sort** in the mod menu and restart if prompted.

## Sort your hand

Look above **End Turn**. Click **Sort off** to sort your hand. Click the green **Sort on** button to restore the original order.

Choose a rule from the menu beside the button. It takes effect immediately if sorting is on, or the next time you turn it on.

| Rule | First priority | Tie-breaker |
| --- | --- | --- |
| **Type** | Card type | Cheapest first |
| **Energy** | Current energy cost, lowest first | Card type |

- **Type order** is Attack → Skill → Power → Status → Curse → Quest → Other.
- **Energy order** is numbered costs → **X** → no energy cost. Stars don't affect the order.
- Cards with the same type and cost keep their original order.

New cards move straight to their sorted slots. **Number keys follow the visible slots**, so a draw or discount can change a card's number.

Sorting only changes your view. Card effects and other players are unaffected. Turning sorting off shows the game's current hand, including any draws, discards and transformations.

<details>
<summary>Controller shortcuts</summary>

| Action | Input |
| --- | --- |
| Reach the buttons from a card | **Down** |
| Switch buttons | **Left** or **Right** |
| Activate a button or choose a rule | **Select** |
| Move through the menu | **Up** or **Down** |
| Close the menu | **Cancel** |
| Return from the buttons to the hand | **Up** or **Cancel** |

</details>

<details>
<summary>Settings and troubleshooting</summary>

**What gets saved?** The first fight starts with sorting off and **Type** selected. Both settings carry across local profiles, runs and restarts. If the settings file can't be written, your choices last until you quit.

**How do I change the language?** Change it in the game. The controls and tooltips follow your game language immediately, with English as the fallback.

**Why are the buttons disabled?** They lock during targeting, card selection and queued plays.

**Why hasn't a card moved yet?** If a card's energy cost is rolling, Hand Sort waits for the animation to finish before moving it.

**Why is the mod missing?** Check that `mods/HandSort/` contains `HandSort.dll` and `HandSort.json` directly.

**How do I reset or uninstall?** Quit the game. To reset both settings, delete `HandSort.cfg` from the game's user data folder (`user://`). To uninstall, remove `mods/HandSort/`.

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
