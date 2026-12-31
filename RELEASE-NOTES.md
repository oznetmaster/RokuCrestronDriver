# Roku V2 0.3.0-beta.1

Contains Crestron driver build `0.1.000.0027`. Requires Crestron Home 4.013.0179 Early Access or later with Crestron Drivers SDK 30 support.

- Adds **App List Changed** and change events for selected app ID, selected app name, playback app and playback state.
- Keeps Home events available independently of the optional grid. The forthcoming Touchpanel Direct 1.1 release can use the published list without a Home sequence.
- Roku requests a list on connection, reconnection, opening the grid, seeing an unfamiliar active app or running **Refresh Apps** (`refreshApps`). A remote installation can go unnoticed on an idle grid. Reopen the grid or run **Refresh Apps** to request the list without launching anything. The driver still checks player availability, active app and playback.

## Updating

Back up Home and record the source ID before updating. Verify normal control and the selected app in Configure Pro. Live grid updates require the forthcoming Touchpanel Direct 1.1 release. When available, enable the grid on the player and match its Home media source ID to the panel profile. Leave the option off for event-only programming.

See [installation and configuration](https://github.com/oznetmaster/RokuCrestronDriver/blob/native-v2-v0.3.0-beta.1/HELP.md) and the [event reference](https://github.com/oznetmaster/RokuCrestronDriver/blob/native-v2-v0.3.0-beta.1/HELP.md#home-programming-events).

## Release validation

Earlier lab build 0.1.000.0026 supplied the tested runtime source. The public build was compiled and checked offline without a new processor installation. Passed 87 Roku V2 media tests, shared app-grid cases on both frameworks, and the public packaging guard. Dependency notices match the frozen merge-input inventory.
