using Crestron.DeviceDrivers.SDK.EntityModel.Attributes;

namespace RokuCrestronDriverV2;

// Action sequences issue one pulse through the same handlers as native media commands.
public sealed partial class RokuPlayer
	{
	[EntityCommand (Id = "rokuPlay", FriendlyName = "Roku Play")]
	[EntityCommandMetadata (Programmable = true)]
	public void PerformPlay () => Play (CommandFunction.Pulse);

	[EntityCommand (Id = "rokuPause", FriendlyName = "Roku Pause")]
	[EntityCommandMetadata (Programmable = true)]
	public void PerformPause () => Pause (CommandFunction.Pulse);

	[EntityCommand (Id = "rokuPlayPause", FriendlyName = "Roku Play Pause")]
	[EntityCommandMetadata (Programmable = true)]
	public void PerformPlayPause () => PlayPause (CommandFunction.Pulse);

	[EntityCommand (Id = "rokuRewind", FriendlyName = "Roku Rewind")]
	[EntityCommandMetadata (Programmable = true)]
	public void PerformRewind () => Rewind (CommandFunction.Pulse);

	[EntityCommand (Id = "rokuFastForward", FriendlyName = "Roku Fast Forward")]
	[EntityCommandMetadata (Programmable = true)]
	public void PerformFastForward () => FastForward (CommandFunction.Pulse);

	[EntityCommand (Id = "rokuInstantReplay", FriendlyName = "Roku Instant Replay")]
	[EntityCommandMetadata (Programmable = true)]
	public void PerformInstantReplay () => InstantReplay (CommandFunction.Pulse);
	}