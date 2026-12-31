# Install and configure Roku V2

Requires Crestron Home 4.013.0179 Early Access or later with Crestron Drivers SDK 30 support.

1. On the Roku, open **Settings → System → Advanced system settings → Control by mobile apps → Network access** and select a setting that allows control from the Crestron processor. Menu wording varies by Roku firmware.
2. Install the beta using the Driver Feed Installer with prereleases enabled, or sideload the release `.pkg` into Crestron Home.
3. Enter the Roku's local IP address or hostname and connect its logical HDMI output to the room's display or switch in Configure Pro. The processor must reach the Roku on TCP port 8060.
4. Select the Roku source and verify navigation and transport. Check **Roku Control Ready** when diagnosing commands.

Resume on source selection and availability protection are optional. Enable playback protection only after setting the Home media source ID and verified SSH connection settings for the processor.

For the optional Touchpanel Direct app grid, leave it disabled for ordinary Home controls. See the [configuration guide](README.md#touchpanel-direct-app-grid) for player source IDs and grid status.

## Home programming events

The events work even when the optional Touchpanel Direct grid is off. In Configure Pro, choose a player event as the trigger for a sequence. For example, use **App List Changed** to notify an installer when the available apps change. No sequence is required to refresh a grid.

| Event ID | What changed |
| --- | --- |
| `appListChanged` | Installed app added, removed, renamed or replaced |
| `selectedAppChanged` | Selected app ID |
| `selectedAppNameChanged` | Selected app display name |
| `nowPlayingAppChanged` | App reporting playback |
| `nowPlayingStateChanged` | Playback state |

The first successful app list establishes a baseline. Receiving the same list in a different order does not trigger **App List Changed**. The event has no list payload. Read `appList` for the current entries. The forthcoming Touchpanel Direct 1.1 release receives the replacement list through the local subscription.

Roku requests a list on connection, reconnection, opening the grid, seeing an unfamiliar active app or running **Refresh Apps** (`refreshApps`). A remote installation can go unnoticed on an idle grid. Reopen the grid or run **Refresh Apps** to request the list without launching anything. The driver still checks player availability, active app and playback. Roku ECP does not supply a programme title through this integration.
