# Roku Crestron Home driver V2

Current beta: 0.2.0-beta.1, driver build 0.1.000.0025.

Requires Crestron Home 4.013.0179 Early Access or later with Crestron Drivers SDK 30 support.

The driver uses Roku ECP over the local network. See [installation and configuration](HELP.md) and the [changelog](CHANGELOG.md).

Clone with `git clone --recurse-submodules`. In an existing checkout, run `git submodule update --init --recursive`. The checkout pins CrestronHomeMediaCommon at `shared/CrestronHomeMediaCommon`.

The driver is licensed under [MIT with Commons Clause and a system integration exception](LICENSE). The [attributions](ATTRIBUTIONS.md) identify protocol and dependency sources.

## Touchpanel Direct app grid

Leave **Enable Touchpanel Direct app grid** off for ordinary Home controls. A new installation or upgrade leaves the grid off even when playback protection already uses the source ID.

To show installed apps on a compatible Touchpanel Direct project, enable the option on each participating player and supply its **Home media source ID**. Use the source ID from Home, not the device ID. Assign each player a distinct ID, including players in the same room. The grid works independently of playback protection. Match that player and source in the panel profile.

Read `appGridStatus` to check the connection. **Disabled** opens no listener. **Waiting for player** needs a ready player with a catalogue. **Listening** means the processor-local service is waiting for Touchpanel Direct. **Connected** means a subscriber has connected. For **Port unavailable**, check for another source using the same local port (20000 plus the last four decimal digits of the source ID), resolve the overlap and reapply the setting. Never expose this port on the LAN. Turning the option off closes the subscription and keeps the normal Home commands available.
