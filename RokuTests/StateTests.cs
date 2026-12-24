// Copyright (c) 2026 Neil Colvin. MIT with Commons Clause. See LICENSE.
using Roku.Ecp;
using RokuCrestronDriverV2;

internal static class StateTests
	{
	internal static async Task RunAsync (Action<bool, string> check)
		{
		using var gate = new SemaphoreSlim (1, 1);
		using var stop = new CancellationTokenSource ();
		var phases = new List<PollPhase> ();
		Task command = null;
		int waits = 0;
		await RokuPoll.RunAsync (gate, phase =>
			{
			phases.Add (phase);
			if (phases.Count == 1)
				{
				command = gate.WaitAsync ();
				}

			return Task.FromResult (phase == PollPhase.ActiveApp ? PollResult.RefreshDue : PollResult.Success);
			}, async token =>
			{
			if (++waits == 1)
				{
				await command;
				check (phases.Count == 1, "queued command precedes further reads");
				gate.Release ();
				return;
				}

			stop.Cancel ();
			}, stop.Token);
		check (phases.SequenceEqual (new[] { PollPhase.Identity, PollPhase.Identity, PollPhase.ActiveApp, PollPhase.InstalledApps }), "resume on next interval");
		check (gate.CurrentCount == 1 && waits == 2, "no busy spin");
		check (RokuPoll.Next (PollPhase.Identity, PollResult.CheckPresence) == PollPhase.Presence, "identity fallback");
		check (RokuPoll.Next (PollPhase.Presence, PollResult.Success) == PollPhase.Wait, "description cannot establish control");
		check (RokuPoll.Next (PollPhase.ActiveApp, PollResult.Success) == PollPhase.Wait, "skip inventory until due");
		check (RokuPoll.Next (PollPhase.InstalledApps, PollResult.Missed) == PollPhase.Wait, "retain session on inventory failure");
		await RokuPoll.RunAsync (gate, phase => Task.FromResult (PollResult.Stop),
			token => throw new Exception ("stale session waited"), CancellationToken.None);
		check (gate.CurrentCount == 1, "stop releases command gate");

		check (RokuPoll.Next (PollPhase.Identity, PollResult.Asleep) == PollPhase.Wait, "sleep skips app, playback and inventory reads");
		var playing = new RokuPlayer.Feedback { PowerMode = "PowerOn", AppId = "12", AppName = "Test", Playback = new RokuPlayback ("pause", 120, 340, false, "12"), Online = true, ControlReady = true };
		check (playing.HasRoute, "awake HDMI route");
		foreach (var mode in new[] { "Standby", "Suspend" })
			{
			var idle = playing.WithPowerMode (mode);
			check (idle.HasRoute && idle.Power == playing.Power && idle.PowerMode == mode, mode + " retains logical power and routing");
			check (idle.ControlReady && idle.Online && idle.AppId == "" && idle.AppName == "" && idle.Playback == RokuPlayback.Empty, mode + " clears stale playback only");
			check (idle.WithPowerMode ("PowerOn").HasRoute, mode + " wake has no route edge");
			}

		check (!playing.WithPowerMode ("PowerOff").HasRoute, "real off clears route");
		check (!playing.WithPowerMode (null).HasRoute && !playing.WithPowerMode ("Unknown").HasRoute, "unknown power cannot assert a route");

		int sends = 0;
		int confirms = 0;
		int recovered = 0;
		Task LostReply ()
			{
			++sends;
			throw new TaskCanceledException ();
			}

		Task<bool> Confirm () => Task.FromResult (++confirms == 1);
		await RokuWake.RunAsync (() => Task.FromResult ("PowerOn"), LostReply, Confirm, () => ++recovered, CancellationToken.None);
		check (sends == 0 && confirms == 0, "awake player keeps its app");
		await RokuWake.RunAsync (() => Task.FromResult ("Standby"), LostReply, Confirm, () => ++recovered, CancellationToken.None);
		check (sends == 1 && confirms == 1 && recovered == 1, "lost acknowledgement confirmed without second Home");
		try
			{
			await RokuWake.RunAsync (() => Task.FromResult ("Suspend"), LostReply, Confirm, () => ++recovered, CancellationToken.None);
			throw new Exception ("lost error");
			}
		catch (TaskCanceledException)
			{
			check (sends == 2 && confirms == 2 && recovered == 1, "unconfirmed timeout preserved");
			}

		using var cancel = new CancellationTokenSource ();
		try
			{
			await RokuWake.RunAsync (() =>
				{
				cancel.Cancel ();
				return Task.FromResult ("PowerOff");
				}, LostReply, Confirm, () => ++recovered, cancel.Token);
			throw new Exception ("missing cancellation");
			}
		catch (OperationCanceledException)
			{
			check (sends == 2, "no Home after retirement");
			}

		var availability = new RokuAvailability (new object (), () => { });
		availability.Identity ("test");
		availability.Miss ();
		check (availability.Phase == RokuPresence.Holding, "one miss holds availability");
		availability.Stop ();
		availability.Identity ("stale");
		check (availability.Phase == RokuPresence.Stopped && !availability.ControlReady, "retired response ignored");
		}
	}
