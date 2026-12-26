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
