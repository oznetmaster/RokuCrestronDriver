# Install and configure Roku V2

Requires Crestron Home 4.013.0179 Early Access or later with Crestron Drivers SDK 30 support.

1. On the Roku, open **Settings → System → Advanced system settings → Control by mobile apps → Network access** and select a setting that allows control from the Crestron processor. Menu wording varies by Roku firmware.
2. Install the beta using the Driver Feed Installer with prereleases enabled, or sideload the release `.pkg` into Crestron Home.
3. Enter the Roku's local IP address or hostname and connect its logical HDMI output to the room's display or switch in Configure Pro. The processor must reach the Roku on TCP port 8060.
4. Select the Roku source and verify navigation and transport. Check **Roku Control Ready** when diagnosing commands.

Resume on source selection and availability protection are optional. Enable playback protection only after setting the Home media source ID and verified SSH connection settings for the processor.

For the optional Touchpanel Direct app grid, leave it disabled for ordinary Home controls. See the [configuration guide](README.md#touchpanel-direct-app-grid) for player source IDs and grid status.
