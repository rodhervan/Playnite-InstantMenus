# Changes

## 0.6.6

Fix upward scrolling in the Playnite Achievements Games list. When a virtualized grid updates row heights, the wheel animation now follows the adjusted scroll position. This prevents a tick from snapping back and the next one moving twice as far.

## 0.6.5

Route wheel input to the innermost scrollable panel before the outer page handles it. Long descriptions now scroll independently and smoothly, with a handoff to the page at the boundary. Add automatic smoothing for other standard WPF scroll viewers, including Filters and General settings. Both additions have individual switches.

## 0.6.4

Keep the maximized main window's padding stable while minimizing on compatible desktop themes. This avoids a redraw that could interrupt the Windows restore animation. The new setting can be disabled in the Instant Menus submenu. Normal window sizing and background artwork are unchanged.

Limit the amount of Details motion consumed by one late render callback so a long frame does not skip a whole wheel animation.

## 0.6.3

Keep the Details cache through short pauses at the top. Release it on window exit or a press of the standard theme minimize button. Quick restores can still stall while WPF finishes rendering.

## 0.6.2

Keep an ongoing wheel gesture on the overview when the description passes under the pointer. A pause, a reversal or moving the pointer allows the description to receive new wheel input.

## 0.6.1

Adds an optional Details page cache for wheel scrolling. The cache is enabled by default and released after scrolling stops. The add-on leaves existing theme caches intact.

## 0.6.0

Initial baseline for Playnite Desktop.

- Open quick actions in the Details sidebar and use More for the full menu.
- Disable WPF menu fades in Playnite and shorten Details artwork and library search delays.
- Smooth sidebar, Grid, List and overview scrolling with gentle acceleration and immediate direction reversal.
- Adjust six independent switches or run the 20-second diagnostic under Extensions → Instant Menus.

The first List opening delay and third-party video waits remain.
