# Instant Menus for Playnite

A community add-on for Playnite Desktop on Windows. Right-click a game in the Details sidebar to open a compact menu with Play or Install, Favorites and **More…**. More selects the game and opens the full Playnite menu with extension commands. The quick menu leaves the previous details visible until you choose More or select a game.

![Illustrated sidebar motion with the extension off and Instant Menus 0.3 enabled](docs/scroll-replay-v6.svg)

*Three wheel ticks, a five-tick burst, then the same sequence in reverse. Both sides start together. The right side smooths the motion between recorded positions. Version 0.6 introduced a different acceleration curve.*

## Install or remove

1. Download the **.pext** file from [Releases](https://github.com/rodhervan/Playnite-InstantMenus/releases).
2. Open it with Playnite, review the prompt and restart Playnite.
3. Use Desktop mode. Try an ordinary right-click on a single game. Modified clicks and multiple selections retain the normal route.

To undo, disable or uninstall Instant Menus in Playnite's installed generic add-ons and restart. No system animation settings are changed. The plugin overrides the WPF menu animation resource inside Playnite, smooths sidebar wheel input and skips a recognized 150 ms Details artwork delay. It leaves other plugins’ settings alone. Play, Install and Favorites invoke real library actions.

## Adjust the behavior

In the Playnite main menu open **Extensions → Instant Menus**. Each command names the action it will take. All ten options start enabled and persist across restarts.

| Switch | Effect |
|---|---|
| Gentle acceleration | Overlap 190 ms wheel movements and discard the remaining glide on reversal. Disable to return to the 115 ms fast-start curve. |
| Sidebar smoothing | Smooth the game list in Details view. |
| Grid smoothing | Smooth the cover grid. |
| List smoothing | Smooth the tabular game list. |
| Details panel smoothing | Keep an ongoing page scroll moving when the description slides under the pointer. Pause and start over the description to scroll the text separately. |
| Game description smoothing | Scroll an overflowing description independently. A wheel tick past the end continues on the surrounding page. |
| Other scroll areas | Smooth vertical wheel input in standard WPF scroll viewers, including Filters, General settings and the Games list in Playnite Achievements. Custom controls, embedded browsers and controls that handle input earlier may have different behavior. |
| Details page caching | Reuse rendered content and pause supported achievement rarity glows while navigating the overview. The cache can activate on pointer entry and expires after 2.4 seconds idle at the top or 1.25 seconds elsewhere. Leaving the window or pressing the supported title bar minimize button releases it early. Disable this if a theme shows rendering issues. |
| Keep maximized layout during minimize | Retain the main window's 8-unit border padding through minimize on compatible desktop themes. This avoids an extra layout change and keeps the standard Windows restore animation. Returning to windowed mode releases the override. |
| Faster library search | Shorten the recognized main search delay from 100 to 80 ms. Disable if filtering interrupts typing. |

Disabling a region returns wheel input there to Playnite. Modified wheel input is excluded. A standard tick moves 150 device-independent pixels in the library lists, 90 in the overview and description, and 48 in other panels. Each animation stops at the boundary if closer. A delayed panel frame advances the scroll animation by at most 32 ms. The glide can take longer if rendering stalls.

## Compatibility

Tested on Playnite 10.68 with Helium. Other themes or releases can use different templates. The extension uses WPF class handlers and inspects some controls by name, beyond the stable SDK. Fullscreen mode is excluded. A blocked interface thread can still stop animation.

## Development

On Windows with Playnite installed, .NET Framework 4.8 and PowerShell, run these from the repository root in an interactive desktop session.

```powershell
.\build.ps1
.\test.ps1
```

For a portable installation pass the Playnite directory as the first argument to both scripts. Build compiles the plugin, checks WPF menu behavior and uses Playnite Toolbox to pack the extension. The test opens a temporary window with 10,000 synthetic rows. No real library is required for these checks.

[Benchmarks and reproduction steps](docs/TESTING.md) · [Changes](CHANGELOG.md)

The plugin contains no telemetry. When reporting a problem, include the Playnite version, theme, view, input device and steps. Omit library exports, account details and raw logs.
