# Changelog

## [0.3.0-beta.1](https://github.com/oznetmaster/RokuCrestronDriver/releases/tag/native-v2-v0.3.0-beta.1)

- Adds **App List Changed** and change events for selected app ID, selected app name, playback app and playback state.
- Keeps Home events available independently of the optional grid. The forthcoming Touchpanel Direct 1.1 release can use the published list without a Home sequence.
- Roku requests a list on connection, reconnection, opening the grid, seeing an unfamiliar active app or running **Refresh Apps** (`refreshApps`). A remote installation can go unnoticed on an idle grid. Reopen the grid or run **Refresh Apps** to request the list without launching anything. The driver still checks player availability, active app and playback.
- Driver build 0.1.000.0027; SDK 30.

## [0.2.0-beta.1](https://github.com/oznetmaster/RokuCrestronDriver/releases/tag/native-v2-v0.2.0-beta.1)

- Optional processor-local Touchpanel Direct app grid, disabled by default.
- Independent app catalogue publication per configured player and updated common media source pin.
- Driver build 0.1.000.0025; SDK 30.

## 0.1.0-beta.1

- First public beta. Controls compatible Roku players on the local network via the Roku External Control Protocol.
- Adds Home navigation, transport controls, Now Playing and optional resume on source selection.
- Optional availability and playback protection keep Home routing steady and can pause unsolicited on-demand playback. Playback protection requires verified processor SSH and the Home source ID.
- Uses RokuEcpClient 1.0.0.
