// Copyright (c) 2026 Neil Colvin. MIT with Commons Clause. See LICENSE.
using HomeMediaAvailability;

namespace RokuCrestronDriverV2;

internal enum RokuPresence
	{
	Offline,
	Ready,
	Holding,
	Stopped
	}

// Access under the driver's lifecycle lock, including expiry callbacks.
// Only device-info establishes control. A description can extend an existing hold.
internal sealed class RokuAvailability
	{
	private readonly MediaAvailability _signal;
	private readonly Action _expire;
	internal RokuPresence Phase { get; private set; }
	private int _missed;
	private string _serial = "";
	private int _epoch;

	internal bool Enabled
		{
		get;
		private set;
		}

	internal bool ControlReady => Phase == RokuPresence.Ready;

	internal static readonly TimeSpan _presenceLifetime = TimeSpan.FromSeconds (25);

	internal RokuAvailability (object gate, Action expire)
		{
		_expire = expire;
		_signal = new MediaAvailability (gate, ready =>
		{
			if (ready || Phase != RokuPresence.Holding)
				{
				return;
				}

			Phase = RokuPresence.Offline;
			++_epoch;
			_expire ();
		});
		}

	internal void Enable (bool enabled)
		{
		if (Phase == RokuPresence.Stopped || Enabled == enabled)
			{
			return;
			}

		Enabled = enabled;
		++_epoch;
		if (!enabled)
			{
			_signal.Cancel ();
			if (_missed >= 2)
				{
				_signal.SetNow (false);
				}
			}

		_signal.Enable (enabled);
		if (enabled && Phase == RokuPresence.Holding)
			{
			_ = _signal.LostAsync ();
			}
		}

	internal void Identity (string serial)
		{
		if (Phase == RokuPresence.Stopped)
			{
			return;
			}

		++_epoch;
		_missed = 0;
		_serial = serial.Trim ();
		Phase = RokuPresence.Ready;
		_signal.SetNow (true);
		}

	internal (string Serial, int Epoch)? Miss ()
		{
		if (Phase is RokuPresence.Offline or RokuPresence.Stopped)
			{
			return null;
			}

		Phase = RokuPresence.Holding;
		if (_missed < 2)
			{
			++_missed;
			}

		if (!Enabled)
			{
			if (_missed >= 2)
				{
				_signal.SetNow (false);
				}

			return null;
			}

		_ = _signal.LostAsync ();
		return _serial.Length == 0 ? null : (_serial, _epoch);
		}

	internal void ConfirmPresence (int epoch)
		{
		if (epoch == _epoch && Enabled && Phase == RokuPresence.Holding)
			{
			_signal.ConfirmPresence (_presenceLifetime);
			}
		}

	internal void Stop ()
		{
		++_epoch;
		Phase = RokuPresence.Stopped;
		_signal.Cancel ();
		}
	}
