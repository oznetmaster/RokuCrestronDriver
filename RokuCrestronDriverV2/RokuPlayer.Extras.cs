// Copyright (c) 2026 Neil Colvin. MIT with Commons Clause. See LICENSE.
using Crestron.DeviceDrivers.EntityModel;
using Crestron.DeviceDrivers.EntityModel.Data;
using Crestron.DeviceDrivers.SDK.EntityModel.Attributes;
namespace RokuCrestronDriverV2;

public sealed partial class RokuPlayer
	{
	private async Task ReadTimelineAsync (Session session, string app)
		{
		var generation = Interlocked.Increment (ref session._timelineGeneration);
		var next = RokuPlayback.Empty;
		bool received = app.Length == 0;
		try
			{
			if (app.Length != 0 && Current.PowerMode == "PowerOn")
				{
				using var deadline = CancellationTokenSource.CreateLinkedTokenSource (session.Token);
				deadline.CancelAfter (2000);
				var value = await session.Client.GetPlaybackAsync (deadline.Token).ConfigureAwait (false);
				if (value.App.Length == 0 || value.App == app)
					{
					next = value;
					received = true;
					}
				}
			}
		catch (Exception error) when (IsEcpFailure (error) || error is ObjectDisposedException)
			{
			}

		if (session.Token.IsCancellationRequested)
			{
			return;
			}

		lock (_lifecycle)
			{
			var f = Current;
			if (_disposed || _session != session || generation != session._timelineGeneration || !f.Online || f.AppId != app)
				{
				return;
				}

			var before = SafeStatus (f);
			Monitor.Report (received && f.ControlReady ? next.State == "play" : null,
				 next.ConfirmedNonLive && !next.Live && next.App == app && app.Length > 0,
				 app + "@" + next.Duration, next.State == "pause");
			if (f.Playback != next)
				{
				UpdateFeedback (f with
					{
					Playback = next
					});
				}

			var after = SafeStatus (Current);
			if (before != after)
				{
				FeedbackChanged (() => NotifyPropertyChanged ("mediaPlayback:status", CreateValueForObject (before), CreateValueForObject (after)));
				}
			}
		// Send a heartbeat even when paused. Never publish an obsolete poll after a change.
		var snapshot = Current;
		if (_disposed || !ReferenceEquals (session, _session) || generation != session._timelineGeneration ||
			 !snapshot.Online || snapshot.AppId != app)
			{
			return;
			}

		SendPlayback (session.Host, snapshot.PowerMode == "PowerOn" ? app : "", snapshot.AppName, next);
		}

	[EntityDataType (Id = "mediaPlayback:PlaybackStatus")]
	public enum PlaybackStatus
		{
		NoMedia, Loading, Open, Closing, Play, Pause, Stop, Step, ReverseScan, ForwardScan, ScreenSaver, Other
		}

	internal static PlaybackStatus? Status (string state) => state switch
		{
			"play" => PlaybackStatus.Play,
			"pause" => PlaybackStatus.Pause,
			"buffer" or "buffering" => PlaybackStatus.Loading,
			"forward" => PlaybackStatus.ForwardScan,
			"rewind" => PlaybackStatus.ReverseScan,
			"" => null,
			_ => PlaybackStatus.Other
			};

	[EntityProperty (Id = "mediaPlayback:status")]
	public PlaybackStatus? PlaybackStatusValue
		{
		get
			{
			lock (_lifecycle)
				{
				return SafeStatus (Current);
				}
			}
		}

	[EntityProperty (Id = "deviceInformation:serialNumber")]
	public string SerialNumber => Current.Serial;

	[EntityProperty (Id = "deviceInformation:firmwareVersion")]
	public string FirmwareVersion => Current.Firmware;

	[EntityProperty (Id = "rokuFindRemoteSupported")]
	public bool SupportsFindRemote => Current.FindRemote;

	[EntityProperty (Id = "rokuPlayback")]
	public string PlayerState => Current.Playback.State;

	[EntityProperty (Id = "rokuPositionMs")]
	public long PositionMs => Current.Playback.Position;

	[EntityProperty (Id = "rokuDurationMs")]
	public long DurationMs => Current.Playback.Duration;

	[EntityProperty (Id = "rokuIsLive")]
	public bool IsLive => Current.Playback.Live;

	private void PublishExtra (Feedback before, Feedback next)
		{
		if (!next.ControlReady || !next.Online || before.AppId != next.AppId)
			{
			var oldStatus = SafeStatus (before);
			if (before.ControlReady && next.ControlReady && next.Online && before.Playback.State != "play")
				{
				Monitor.Report (false, false, next.AppId);
				}
			else
				{
				Monitor.Reset ();
				}

			PlaybackStatus? status = SafeStatus (next);
			if (oldStatus != status)
				{
				FeedbackChanged (() => NotifyPropertyChanged ("mediaPlayback:status", CreateValueForObject (oldStatus), CreateValueForObject (status)));
				}
			}

		FeedbackChanged (() => NotifyExtra (before, next));
		}

	private void NotifyExtra (Feedback before, Feedback next)
		{
		if (before.Serial != next.Serial)
			{
			NotifyPropertyChanged ("deviceInformation:serialNumber", new DriverEntityValue (before.Serial), new DriverEntityValue (next.Serial));
			}

		if (before.Firmware != next.Firmware)
			{
			NotifyPropertyChanged ("deviceInformation:firmwareVersion", new DriverEntityValue (before.Firmware), new DriverEntityValue (next.Firmware));
			}

		if (before.FindRemote != next.FindRemote)
			{
			NotifyPropertyChanged ("rokuFindRemoteSupported", new DriverEntityValue (before.FindRemote), new DriverEntityValue (next.FindRemote));
			}

		if (before.Playback.State != next.Playback.State)
			{
			NotifyPropertyChanged ("rokuPlayback", new DriverEntityValue (before.Playback.State), new DriverEntityValue (next.Playback.State));
			}

		if (before.Playback.Position != next.Playback.Position)
			{
			NotifyPropertyChanged ("rokuPositionMs", new DriverEntityValue (before.Playback.Position), new DriverEntityValue (next.Playback.Position));
			}

		if (before.Playback.Duration != next.Playback.Duration)
			{
			NotifyPropertyChanged ("rokuDurationMs", new DriverEntityValue (before.Playback.Duration), new DriverEntityValue (next.Playback.Duration));
			}

		if (before.Playback.Live != next.Playback.Live)
			{
			NotifyPropertyChanged ("rokuIsLive", new DriverEntityValue (before.Playback.Live), new DriverEntityValue (next.Playback.Live));
			}

		if (ModelOf (before) != ModelOf (next))
			{
			NotifyPropertyChanged ("deviceInformation:model", new DriverEntityValue (ModelOf (before)), new DriverEntityValue (ModelOf (next)));
			}
		}

	[EntityCommand (Id = "menuButton:search")]
	public void NativeSearch ([EntityParameter] CommandFunction action) => SendKey ("Search", action);

	[EntityCommand (Id = "rokuSearch", FriendlyName = "Roku Search")]
	[EntityCommandMetadata (Programmable = true)]
	public void PerformSearch () => NativeSearch (CommandFunction.Pulse);

	[EntityCommand (Id = "numericKeypad:asterisk")]
	public void NativeOptions ([EntityParameter] CommandFunction action) => SendKey ("Info", action);

	[EntityCommand (Id = "rokuOptions", FriendlyName = "Roku Options")]
	[EntityCommandMetadata (Programmable = true)]
	public void PerformOptions () => NativeOptions (CommandFunction.Pulse);

	[EntityCommand (Id = "numericKeypad:backspace")]
	public void NativeBackspace ([EntityParameter] CommandFunction action) => SendKey ("Backspace", action);

	[EntityCommand (Id = "rokuBackspace", FriendlyName = "Roku Backspace")]
	[EntityCommandMetadata (Programmable = true)]
	public void PerformBackspace () => NativeBackspace (CommandFunction.Pulse);

	[EntityCommand (Id = "numericKeypad:enter")]
	public void NativeEnter ([EntityParameter] CommandFunction action) => SendKey ("Enter", action);

	[EntityCommand (Id = "rokuEnter", FriendlyName = "Roku Enter")]
	[EntityCommandMetadata (Programmable = true)]
	public void PerformEnter () => NativeEnter (CommandFunction.Pulse);


	[EntityCommand (Id = "rokuFindRemote", FriendlyName = "Roku Find Remote")]
	[EntityCommandMetadata (Programmable = true)]
	public void FindRemote ()
		{
		if (Online && SupportsFindRemote)
			{
			SendKey ("FindRemote", CommandFunction.Pulse);
			}
		}

	[EntityCommand (Id = "rokuTypeText", FriendlyName = "Roku Keyboard Text")]
	public void TypeText ([EntityParameter] string text) => Dispatch (async session =>
	{
		await session.Client.TypeAsync (text, session.Token).ConfigureAwait (false);
		Accept (session, "keyboard text");
	}, "Keyboard");

	[EntityCommand (Id = "numericKeypad:number")]
	public void Digit ([EntityParameter (RangeMinimum = 0, RangeMaximum = 9)] long value, [EntityParameter] CommandFunction action)
		{
		if (value is >= 0 and <= 9 && action != CommandFunction.Low)
			{
			TypeText (value.ToString (System.Globalization.CultureInfo.InvariantCulture));
			}
		}

	[EntityCommand (Id = "rokuLaunchContent", FriendlyName = "Roku Launch Content")]
	[EntityCommandMetadata (Programmable = true)]
	public void LaunchContent ([EntityParameter] string appId, [EntityParameter] string contentId, [EntityParameter] string mediaType)
		 => Dispatch (async session =>
	{
		if (!RokuEcpClient.IsApplicationId (appId) || !Current.Apps.ContainsKey (appId))
			{
			throw new InvalidOperationException ("Choose an installed Roku app.");
			}

		await session.Client.LaunchContentAsync (appId, contentId, mediaType, session.Token).ConfigureAwait (false);
		Accept (session, "launch content");
	}, "Launch content");
	}