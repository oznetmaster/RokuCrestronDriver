# Roku V2 0.2.0-beta.1

Roku V2 0.2.0-beta.1 contains Crestron driver build 0.1.000.0025. Requires Crestron Home with Crestron Drivers SDK 30 support (4.013.0179 Early Access or later).

- Adds the optional Touchpanel Direct app grid, off by default. Enable it for each participating player and configure its Home media source ID. Normal Roku ECP and Home control continue to work with the grid disabled.
- Keeps separate app catalogues and source IDs for each participating player.
- Uses RokuEcpClient 1.0.0 and the shared media helpers at [519d700](https://github.com/oznetmaster/CrestronHomeMediaCommon/tree/519d70073225cb004820168b0fee8cf4f8ca5ab5).

Earlier development build 0.1.000.0024 was tested in the lab. The new public build is rebuilt from those reviewed sources and checked offline. See [installation and configuration](HELP.md).

Release validation: 80 Roku V2 media cases; shared app-grid loopback cases on .NET Framework 4.7.2 and .NET 10; 24 public packaging guard cases. The embedded notices match the exact compiled merger inputs.
