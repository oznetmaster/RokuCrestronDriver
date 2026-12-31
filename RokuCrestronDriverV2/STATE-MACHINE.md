# Roku poll, availability and wake

RokuPoll.cs contains the transition table and asynchronous poll runner. RokuPlayer.cs performs the ECP requests. A session owns one runner. Read phases try the command semaphore without queuing and release it before advancing. A command already waiting on the semaphore can run between reads. Contention skips the rest of the turn. It never counts as a missed identity check.

| Phase | Result | Next phase |
| --- | --- | --- |
| Identity | Valid player response | ActiveApp |
| Identity | Miss with a known serial and protected availability | Presence |
| Presence | Matching description or failure | Wait |
| ActiveApp | Inventory requested | InstalledApps |
| ActiveApp | No request pending | Wait |
| InstalledApps | Success or failure | Wait |
| Any read | Busy or unhandled miss | Wait |
| Wait | Three seconds elapsed | Identity |
| Any phase | Session replaced or cancelled | Stop and retire |

Roku requests a list on connection, reconnection, opening the grid, seeing an unfamiliar active app or running **Refresh Apps** (`refreshApps`). A remote installation can go unnoticed on an idle grid. Reopen the grid or run **Refresh Apps** to request the list without launching anything. The driver still checks player availability, active app and playback. Concurrent requests can share a read. A failed inventory read permits one retry. Timeline feedback runs independently with its existing two-second deadline and generation check. Retirement drains commands, releases held keys and awaits the timeline before disposing the client.

## Presence

A valid device-info response moves Offline or Holding to Ready and resets misses. The first miss from Ready enters Holding and clears control readiness. With protection disabled the second consecutive miss expires availability. With protection enabled the shared availability timer owns expiry. A matching description can extend a hold for the current epoch. Only a new identity read restores control. Stopped is terminal.

## Wake

ReadPower sends Home once for Suspend, Standby or PowerOff. Other modes finish without a key press. Confirm checks for PowerOn even when the acknowledgement timed out. Failed confirmation preserves the original transport error if present. Cancellation stops the sequence.

RokuTests/StateTests.cs tests command priority, availability transitions, retirement, wake cancellation and ambiguous replies. Run the Release build of RokuTests/MediaTests.csproj and execute MediaTests.exe.

## Idle power and routing

| ECP power mode | Home power | HDMI audio and video | Poll after identity | Explicit On or active route |
| --- | --- | --- | --- | --- |
| PowerOn | On | roku | Read active app | Keep current app |
| Suspend or Standby | On | roku | Wait | Send Home once and confirm |
| PowerOff | Off | Empty | Wait | Send Home once and confirm |
| Unknown | Unknown | Empty | Existing discovery | No blind keypress |

The route describes the fixed source connection. It cannot confirm a picture or TV power.
Low power clears app and playback details while keeping the installed app list.
Identity polling continues at the existing interval. Polls never send a wake key.
Confirmed availability expiry still clears the route.

Some players can turn off the TV via HDMI-CEC independently. To prevent that idle action on supported models, open Settings → System → Power → Auto power savings and clear **After 20 minutes of no interaction**. See [Roku support](https://support.roku.com/article/disable-auto-power-savings).
