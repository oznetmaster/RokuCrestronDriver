# Roku Crestron Home driver V2

Beta release **0.3.0-beta.1**, Crestron driver build `0.1.000.0027`.

Requires Crestron Home 4.013.0179 Early Access or later with Crestron Drivers SDK 30 support.

[GitHub release](https://github.com/oznetmaster/RokuCrestronDriver/releases/tag/native-v2-v0.3.0-beta.1) and [NuGet](https://www.nuget.org/packages/CrestronHomeDriver.Roku.RokuCrestronDriverV2/0.3.0-beta.1).

The driver uses Roku ECP over the local network. See [installation and configuration](https://github.com/oznetmaster/RokuCrestronDriver/blob/native-v2-v0.3.0-beta.1/HELP.md) and the [changelog](https://github.com/oznetmaster/RokuCrestronDriver/blob/native-v2-v0.3.0-beta.1/CHANGELOG.md).

Clone with `git clone --recurse-submodules`. In an existing checkout, run `git submodule update --init --recursive`. The checkout pins CrestronHomeMediaCommon at `shared/CrestronHomeMediaCommon`.

The driver is licensed under [MIT with Commons Clause and a system integration exception](https://github.com/oznetmaster/RokuCrestronDriver/blob/native-v2-v0.3.0-beta.1/LICENSE). The [attributions](https://github.com/oznetmaster/RokuCrestronDriver/blob/native-v2-v0.3.0-beta.1/ATTRIBUTIONS.md) identify protocol and dependency sources.

## Touchpanel Direct app grid

Leave **Enable Touchpanel Direct app grid** off for ordinary Home controls. The grid defaults to off. A source ID used for playback protection alone does not enable the grid. Check the setting after upgrading.

To show installed apps on a compatible Touchpanel Direct project, enable the option on each participating player and supply its **Home media source ID**. Home assigns separate media source and device IDs. Use the media source ID here. Assign each player a distinct ID, including players in the same room. The grid works independently of playback protection. Match that player and source in the panel profile.

Read `appGridStatus` to check the connection. **Disabled** opens no listener. **Waiting for player** needs a ready player with a catalogue. **Listening** means the processor-local service is waiting for Touchpanel Direct. **Connected** means a subscriber has connected. For **Port unavailable**, check for another source using the same local port (20000 plus the last four decimal digits of the source ID), resolve the overlap and reapply the setting. Never expose this port on the LAN. Turning the option off closes the subscription and keeps the normal Home commands available.

## Automation and app discovery

Roku requests a list on connection, reconnection, opening the grid, seeing an unfamiliar active app or running **Refresh Apps** (`refreshApps`). A remote installation can go unnoticed on an idle grid. Reopen the grid or run **Refresh Apps** to request the list without launching anything. The driver still checks player availability, active app and playback.

[Configure app list, selection and playback events](https://github.com/oznetmaster/RokuCrestronDriver/blob/native-v2-v0.3.0-beta.1/HELP.md#home-programming-events). Automatic grid updates require a compatible panel profile and the forthcoming Touchpanel Direct 1.1 release. The first list establishes a baseline. A list change updates all subscribed grids without a separate Home sequence.
