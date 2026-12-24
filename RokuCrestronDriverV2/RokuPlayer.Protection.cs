// Copyright (c) 2026 Neil Colvin. MIT with Commons Clause. See LICENSE.
using HomePlaybackProtection;
using Crestron.DeviceDrivers.SDK.EntityModel.Attributes;
using Crestron.DeviceDrivers.EntityModel;
using Crestron.DeviceDrivers.EntityModel.Data;
namespace RokuCrestronDriverV2;

public sealed partial class RokuPlayer
	{
	private readonly PlaybackSettings _routes = new ();
	private PlaybackMonitor? _watch;

	private PlaybackMonitor Monitor => _watch ??= new PlaybackMonitor (_lifecycle, ReportSelection, PauseUnselected)
		{
		Transport = ChangeForSelection,
		OnDecision = value =>
	{
		if (!_disposed)
			{
			FeedbackChanged (() => NotifyPropertyChanged ("playbackProtectionStatus", new DriverEntityValue (value)));
			}
	}
		};

	[EntityProperty (Id = "playbackProtectionStatus")]
	public string ProtectionStatus
		{
		get
			{
			lock (_lifecycle)
				{
				return Monitor.Decision;
				}
			}
		}

	private PlaybackStatus? SafeStatus (Feedback info)
		{
		var status = Status (info.Playback.State);
		return status == PlaybackStatus.Play && !Monitor.PublishPlay ? PlaybackStatus.Other : status;
		}

	private void ReportSelection (bool selected)
		{
		if (_disposed || Current.Playback.State != "play")
			{
			return;
			}

		var play = CreateValueForObject (PlaybackStatus.Play);
		var other = CreateValueForObject (PlaybackStatus.Other);
		FeedbackChanged (() => NotifyPropertyChanged ("mediaPlayback:status", selected ? other : play, selected ? play : other));
		}

	private async Task<bool> ChangeForSelection (bool play, Func<bool> commit, CancellationToken cancel)
		{
		Session? session;
		session = _session;

		if (session == null)
			{
			return false;
			}

		using var deadline = CancellationTokenSource.CreateLinkedTokenSource (cancel, session.Token);
		deadline.CancelAfter (2500);
		var token = deadline.Token;
		await session.Gate.WaitAsync (token).ConfigureAwait (false);
		try
			{
			var fresh = await session.Client.GetPlaybackAsync (token).ConfigureAwait (false);
			lock (_lifecycle)
				{
				var prior = Current.Playback;
				if (_disposed || session != _session || !Current.ControlReady || !fresh.ConfirmedNonLive ||
					 fresh.Live || fresh.App.Length == 0 || fresh.App != Current.AppId || prior.App != fresh.App ||
					 prior.Duration != fresh.Duration || prior.State != fresh.State || fresh.State != (play ? "pause" : "play") ||
					 (play && prior.Position != fresh.Position) || !commit ())
					{
					return false;
					}
				}

			await session.Client.SendKeyAsync (RokuKeyAction.Press, "Play", token).ConfigureAwait (false);
			Accept (session, play ? "Resume on selection" : "Pause on deselection");
			return true;
			}
		finally
			{
			session.Gate.Release ();
			}
		}

	private async Task PauseUnselected (Func<bool> valid, CancellationToken cancel)
		{
		Session? session;
		string app;
		lock (_lifecycle)
			{
			session = _session;
			app = Current.AppId;
			}

		if (session == null || !valid () || app.Length == 0)
			{
			return;
			}

		using var deadline = CancellationTokenSource.CreateLinkedTokenSource (cancel, session.Token);
		deadline.CancelAfter (2000);
		var token = deadline.Token;
		await session.Gate.WaitAsync (token).ConfigureAwait (false);
		try
			{
			// Roku only has a toggle. Require a fresh positive non-live report
			// from the same app and never retry an ambiguous keypress.
			var fresh = await session.Client.GetPlaybackAsync (token).ConfigureAwait (false);
			lock (_lifecycle)
				{
				if (_disposed || session != _session || !valid () || !Current.ControlReady ||
					 Current.AppId != app || !fresh.CanPause (app) || Current.Playback.State != "play")
					{
					return;
					}
				}

			await session.Client.SendKeyAsync (RokuKeyAction.Press, "Play", token).ConfigureAwait (false);
			Accept (session, "Automatic Pause");
			}
		finally
			{
			session.Gate.Release ();
			}
		}
	}