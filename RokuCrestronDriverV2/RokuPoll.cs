// Copyright (c) 2026 Neil Colvin. MIT with Commons Clause. See LICENSE.
namespace RokuCrestronDriverV2;

internal enum PollPhase
	{
	Identity,
	Presence,
	ActiveApp,
	InstalledApps,
	Wait,
	Stopped
	}

internal enum PollResult
	{
	Success,
	RefreshDue,
	Asleep,
	CheckPresence,
	Missed,
	Busy,
	Stop
	}

// Each turn holds the command slot for at most one ECP request. A busy slot skips
// the rest of this turn without charging the player an identity miss.
internal static class RokuPoll
	{
	internal static PollPhase Next (PollPhase phase, PollResult result) => (phase, result) switch
		{
			(PollPhase.Stopped, _) or (_, PollResult.Stop) => PollPhase.Stopped,
			(_, PollResult.Missed or PollResult.Busy) => PollPhase.Wait,
			(PollPhase.Identity, PollResult.Asleep) => PollPhase.Wait,
			(PollPhase.Identity, PollResult.CheckPresence) => PollPhase.Presence,
			(PollPhase.Presence, PollResult.Success) => PollPhase.Wait,
			(PollPhase.Identity, PollResult.Success) => PollPhase.ActiveApp,
			(PollPhase.ActiveApp, PollResult.RefreshDue) => PollPhase.InstalledApps,
			(PollPhase.ActiveApp or PollPhase.InstalledApps, PollResult.Success) => PollPhase.Wait,
			(PollPhase.Wait, PollResult.Success) => PollPhase.Identity,
			_ => throw new InvalidOperationException ("Unexpected Roku poll transition.")
		};

	internal static async Task RunAsync (SemaphoreSlim gate, Func<PollPhase, Task<PollResult>> read,
		Func<CancellationToken, Task> wait, CancellationToken token)
		{
		var phase = PollPhase.Identity;
		try
			{
			while (phase != PollPhase.Stopped)
				{
				token.ThrowIfCancellationRequested ();
				if (phase == PollPhase.Wait)
					{
					await wait (token).ConfigureAwait (false);
					phase = Next (phase, PollResult.Success);
					continue;
					}

				if (!await gate.WaitAsync (0, token).ConfigureAwait (false))
					{
					phase = Next (phase, PollResult.Busy);
					continue;
					}

				try
					{
					token.ThrowIfCancellationRequested ();
					phase = Next (phase, await read (phase).ConfigureAwait (false));
					}
				finally
					{
					gate.Release ();
					}
				}
			}
		catch (OperationCanceledException) when (token.IsCancellationRequested)
			{
			// Owner will drain the last command and release any held keys.
			}
		}
	}

internal enum WakePhase
	{
	ReadPower,
	SendHome,
	Confirm,
	Awake
	}

internal static class RokuWake
	{
	internal static WakePhase Initial (string? powerMode) => powerMode switch
		{
			"Suspend" or "Standby" or "PowerOff" => WakePhase.SendHome,
			_ => WakePhase.Awake
		};

	// A missing HTTP acknowledgement is ambiguous. Never send Home twice.
	internal static async Task RunAsync (Func<Task<string?>> read, Func<Task> wake,
		Func<Task<bool>> confirm, Action unacknowledged, CancellationToken token)
		{
		var phase = WakePhase.ReadPower;
		Exception? failure = null;
		while (phase != WakePhase.Awake)
			{
			token.ThrowIfCancellationRequested ();
			switch (phase)
				{
				case WakePhase.ReadPower:
					phase = Initial (await read ().ConfigureAwait (false));
					break;
				case WakePhase.SendHome:
					try
						{
						await wake ().ConfigureAwait (false);
						}
					catch (Exception error) when (!token.IsCancellationRequested &&
						error is System.Net.Http.HttpRequestException or OperationCanceledException)
						{
						failure = error;
						}

					phase = WakePhase.Confirm;
					break;
				case WakePhase.Confirm:
					if (!await confirm ().ConfigureAwait (false))
						{
						if (failure != null)
							{
							System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture (failure).Throw ();
							}

						throw new InvalidOperationException ("Roku did not report PowerOn after the Home key.");
						}

					if (failure != null)
						{
						unacknowledged ();
						}

					phase = WakePhase.Awake;
					break;
				}
			}
		}
	}
