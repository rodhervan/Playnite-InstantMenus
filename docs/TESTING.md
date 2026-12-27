# Responsiveness checks

Exploratory measurements from one Windows desktop with Helium. Times describe captured desktop changes, excluding mouse hardware and panel latency. Samples are small and warm caches, other extensions and recording cadence can affect results.

| Check | Observed result |
|---|---|
| Windows menu fade and Safe Mode | The transition persisted across displays and Safe Mode. Temporarily disabling Windows menu fade removed the transition but some delay remained. System settings were restored. |
| WPF popup | Check.cs opens a context menu before and after applying the resource override. It requires no popup animation, one opening event and an unchanged system setting. |
| Sidebar | Test.cs exercises Playnite's list control in a reduced WPF template. In the live off/on comparison six single ticks jumped once each with the add-on off and took 6–8 steps each with it on. Longest rapid-scroll gap fell from about 90 to 21 ms. |
| Steam reference | At 144 fps, normalize vertical movement by row pitch. The original add-on moved about 22% farther per tick. Both showed changes about every 18 ms. Steam distributed movement across roughly 200 ms. No app-wide frame cap was established. |
| Right-click | Median across five spaced and four rapid releases was 121 ms for the full menu, 37 ms for Steam and 28 ms for the smaller quick menu. All 15 quick samples were under 40 ms. More opened the native menu on the intended row. Launch and library writes were not exercised. |
| Selection | Alternating games took about 133 ms to show the full menu versus 96 ms reopening on the same game. |
| Artwork | Across five selections the median for the logo and central art to settle fell from 663 to 98 ms with **both** a separate logo fade disabled and the artwork change. First case still took 370 ms. Disabling just the logo fade exposed a mismatch. |
| Heavy input | Alternate scroll-only with selecting a different game and immediately reversing wheel direction. With and without the artwork shortcut, 3/8 combined bursts exceeded 100 ms. Rows drifted, so small differences are inconclusive. |
| Trailer lookup | UI-thread sampling found waits inside Extra Metadata Loader's video path. With on-demand Steam streaming disabled, 0/8 combined bursts exceeded 100 ms. Restoring it produced 3/8, each overlapping video work. This setting is independent of Instant Menus. |
| Other views | Grid, List and Details scrolling jumped to the destination. First List switch took 890 ms and the repeat took 135 ms. Filter toggles showed no comparable issue. |

## Repeat the measurements

- Keep theme, scale, selected row, list position, library and cache state as consistent as possible. Wait for imports. Change one feature at a time.
- For scrolling send isolated wheel detents of magnitude 120, then a burst and reversal. Count distinct positions of a stable row, measure travel and the longest gap while input continues. Check capture drops. Use the same sequence in both apps.
- For menu timing, timestamp simulated button release and desktop frames on the same performance clock. Include separate popup windows. Compare the menu region to its final appearance and mark the first 10% change toward it, ignoring selection and artwork. Dismiss between trials. This is a visual threshold, not proof of click readiness.
- For search enter four characters 70 ms apart, clear after 900 ms and repeat three times. Measure from the last key to the results region reaching 90% of its final change. Check intermediate results for unnecessary refreshes. Switch Grid, List and Details twice, scrolling down and up in each.
- The Instant Menus 20-second measurement command requests continuous rendering. It reports WPF callbacks and timer gaps, not displayed frames.
- [View the individual menu timing samples](results.csv).

## 0.6.0 live comparison

The earlier sidebar capture and this comparison used different sampling methods. Compare the two curves **within this test**. In the same running build, toggle only gentle acceleration. Use six alternating isolated ticks and a reversal pair. Sample desktop frames at one pixel in eight and match a strip of rows against its starting position by minimum absolute intensity error over vertical shifts. Quantization is about 1/24 of the full tick.

| Sidebar measurement | Fast start | Gentle |
|---|---:|---:|
| Final displacement in sampled pixels | 24 | 24 |
| Largest observed step across six ticks, including the first movement | 10 | 2 |
| Time to final sampled position | 106–113 ms | 194–198 ms |

In the gentle reversal pair the opposite tick arrived about 141 ms into the glide. Motion reversed within the next few frames. This is a longer glide with smaller increments, not a reduction in every latency measure.

The separate [view and search runs](views.csv) compare baseline and final builds. A significant change means mean absolute green-channel difference over 3 between consecutive sampled frames in the relevant region. The 90% threshold uses distance to a settled reference, not percentage of physical travel. Animated artwork can affect counts.

| Interaction | Baseline | Final |
|---|---:|---:|
| Details significant changes per tick, down and up | 1 | 14 |
| Grid, two down/up pairs | 1 | 30–31 |
| List, two down/up pairs | 1 | 29–32 |
| Search, median last key to 90% (three queries) | 134 ms | 116 ms |
| Clear search, median (three clears) | 179 ms | 161 ms |
| First switch to List | 890 ms | 895 ms |

A 45 ms search experiment caused intermediate filter updates during typing. At 80 ms the final run showed one refresh per query and one per clear. Three queries are too few to guarantee a speedup across libraries. The first List switch remains slow. The sidebar toggle check in Test.cs also verifies disabled handling and the expected 150-unit travel. The gentle switch was turned off and back on in Playnite and its saved state checked.

## 0.6.1 Details scrolling

Use a template with the Playnite Achievements panel in Helium. Wait for library imports to finish. Send four down/up pairs of one wheel detent each over the header of each page. Compare against the sidebar using the same input timing. The test sampled desktop frames at one pixel in eight and counted changes above a mean absolute green-channel difference of 1.5. Each cell describes eight inputs. The gap is the median of each tick’s longest interval between visible changes, excluding initial latency.

| Region | Median changes before | Median changes after | Median gap before → after |
|---|---:|---:|---:|
| Four pages with visible achievements, range of medians | 4.5–6.5 | 42.5–46 | 64–92 ms → 7–8 ms |
| Two other pages | 15.5–16 | 37.5–40.5 | 25–28 ms → 20 ms |
| Sidebar in the final run | — | 34 | — → 9 ms |

Hiding the lower panel while preserving its layout brought the four affected pages to 16–16.5 changes per tick. With the panel visible, caching the page and temporarily pausing supported rarity glows improved motion. The affected pages first changed after 22.5–24 ms versus 15 ms for the sidebar. Differences in content, travel and contrast influence these counts. They are not frame rates. The synthetic test also checks cache release, existing theme cache ownership and restoration of a bound Boolean after the temporary animation ends.

## 0.6.2 Full-range Details scrolling

Test an overflowing description. Start scrolling the main page with the pointer just above the text. Continue while the description passes under the stationary pointer. The page should keep moving. Pause more than 260 ms and start directly over the text to scroll it independently. Test.cs checks both paths.

On two Helium pages the description took over for two consecutive gaps of about 100 ms during a rapid downward sweep. With the change the last visible movement shifted from 941 to 753 ms and from 849 to 663 ms. Wheel input was repeated at four pointer positions in both directions. Slower sweeps after a pause still showed a separate first-response delay of up to 67 ms.

## 0.6.3 Details cache lifetime

On one maximized Helium page, return to the top and wait 1.75 seconds before scrolling down. Four first visible responses took 66, 20, 79 and 67 ms with the previous hold and 20, 22, 20 and 20 ms with the longer hold. Longer pauses can still expire the cache.

Minimize via the title bar and restore from the taskbar ten times, alternating waits of roughly 1.48, 0.68 and 2.03 seconds in that order. Scroll down and back before all but the first minimize. Median time from restore click to 90% visual recovery fell from 2403 to 796 ms. The slowest updated restore took 1534 ms. The interface thread still waited in WPF renderer synchronization. Results depend on the time between clicks.

## 0.6.4 Maximized restore and late wheel frames

Keep native Windows animations enabled. Test the maximized Desktop main window on Helium. Alternate quick minimize and restore from the taskbar, then repeat using the title bar minimize button. Include a wheel gesture before minimizing. Capture changes relative to the desktop immediately before button release. Check for a tiny moving strip followed by an abrupt full window, as well as the usual expanding window. A foreground or maximized flag by itself does not prove the application has appeared.

With identical simplified artwork in the diagnostic build, changing only whether the window retained its maximized padding gave the following results. The taskbar clicks were about 390 ms apart. The two quick restores took 314 and 327 ms to reach 10% visual recovery with the override off, then 27 and 31 ms with it on. The final build leaves all artwork in place.

| Final build with original artwork | Trials | Time to 10% recovery | Expanding window visible |
|---|---:|---:|---:|
| Taskbar minimize, 309–474 ms before restore | 10 | 29–35 ms | 10/10 |
| Title bar minimize, 371–621 ms before restore | 10 | 27–32 ms | 10/10 |
| After resizing and maximizing again | 4 | 29–33 ms | 4/4 |

Verify the window returns to its original bounds. Test.cs also checks disabling the override, relinquishing padding to the theme and respecting an intervening local value.

For scrolling, pause at the top of Details for about three seconds. Send three downward wheel ticks with approximately 1.8 and 1.4 seconds between them. Repeat four times. All 12 ticks showed intermediate positions. First visible changes took 18–73 ms. A synthetic 240 ms callback gap checks that the animation advances only 32 ms before normal timing resumes. This cannot guarantee a paint while the renderer is unavailable.

## 0.6.5 Nested wheel input and additional panels

Alternate four two-tick runs over a long description with four over the header. Reset the outer page between runs. Track the two scroll offsets separately. In 0.6.4, all four first ticks over the description moved the outer page by 90 units in a single update. In the 0.6.5 test build all eight description ticks moved only the text, and all eight header ticks moved only the page. Check both directions, then scroll the description to the bottom and confirm the next downward tick animates the page.

Check Filters and General settings by sending two ticks down and two up. All four motions in each panel showed intermediate positions. Test.cs also covers an unnamed panel created after startup, the general switch, a stationary gesture that passes over the description and handoff at the text boundary.

## 0.6.6 Virtualized grids

In the Playnite Achievements 4.3.4 overview, start at the top of the Games list. Send 32 downward wheel ticks about 85 ms apart. Pause for half a second, then send 12 upward ticks 350 ms apart and 20 more about 100 ms apart. Use one standard wheel notch per input. Include rows with different heights.

Track the game covers as well as the reported scroll offset. WPF can adjust that offset as rows are measured without moving the visible covers. Check that the covers move in one direction throughout each pass and return to the starting point. At 125% display scaling each isolated tick should move about 60 screen pixels.

In the 0.6.5 run, four of twelve isolated upward ticks returned to their starting position. In the corrected run all twelve moved about 60 pixels. Neither the 64-tick sequence nor a faster run with 56 ticks in each direction showed a visible reversal. The frame comparison sampled the covers every eight screen pixels, so smaller changes may go undetected.

Test.cs exercises both signs of a position correction and a burst of overlapping ticks in a virtualized WPF DataGrid.
