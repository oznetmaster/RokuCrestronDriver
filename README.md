# Roku Crestron Home driver V2

The first public beta, 0.1.0-beta.1, is in preparation. Requires Crestron Home 4.013.0179 Early Access or later with Crestron Drivers SDK 30 support.

The driver uses Roku ECP over the local network. See [installation and configuration](HELP.md) and the [changelog](CHANGELOG.md).

Clone with `git clone --recurse-submodules`. In an existing checkout, run `git submodule update --init --recursive`. The checkout pins CrestronHomeMediaCommon at `shared/CrestronHomeMediaCommon`.

The driver is licensed under [MIT with Commons Clause and a system integration exception](LICENSE). The [attributions](ATTRIBUTIONS.md) identify protocol and dependency sources.
