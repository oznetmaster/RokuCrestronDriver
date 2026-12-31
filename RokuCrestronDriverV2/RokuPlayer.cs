using System.Net;
using System.Net.Http;
using System.Xml;

using Crestron.DeviceDrivers.EntityModel;
using Crestron.DeviceDrivers.EntityModel.Data;
using Crestron.DeviceDrivers.SDK;
using Crestron.DeviceDrivers.SDK.EntityModel;
using Crestron.DeviceDrivers.SDK.EntityModel.Attributes;

namespace RokuCrestronDriverV2;

public sealed partial class RokuPlayer : ReflectedAttributeDriverEntity
	{
	private readonly InventoryEvent _inventoryChanged = new ();

	private sealed class InventoryEvent : EventInstance
		{
		private event Action<DriverEntityEvent> Subscribers = delegate { };

		internal InventoryEvent () : base (new DriverEntityEventDefinition (
			new Dictionary<string, DriverEntityPropertyDefinition> (),
			new DriverEntityLocalizedString ("App List Changed", null)),
			new DriverEntityEventMetadata (true, Array.Empty<string> ())) { }

		public override Action Subscribe (object owner, Action<DriverEntityEvent> send, EntityTypeLookup lookup)
			{
			Subscribers += send;
			return () => Subscribers -= send;
			}

		internal void Emit () => Subscribers (new DriverEntityEvent ("appListChanged", null));
		}

	private readonly HomeMediaAvailability.OrderedCallbacks _effects;

	private void FeedbackChanged (Action publish) => _effects.Post (() =>
	{
		if (!_disposed)
			{
			publish ();
			}
	});

	private readonly object _lifecycle = new ();
	private readonly IComponentLogger _logger;
	private volatile Session? _session;
	private Feedback _feedback = new ();
	private volatile bool _disposed;

	internal DataDrivenConfigurationController Configuration
		{
		get;
		}

	internal RokuPlayer (DriverControllerCreationArgs args, DriverImplementationResources resources) : base (DriverController.RootControllerId)
		{
		_logger = resources.Logger.GetComponentLogger (LoggingConstants.ComponentTypeOther, "Roku ECP");
		AddEvent (this, "appListChanged", _inventoryChanged);
		_effects = new (error => _logger.Warning ("Feedback callback failed (" + error.GetType ().Name + ")."));

		_grid = new MediaGrid.AppGridPublisher ("roku", id =>
			{
			if (!_disposed && Current.ControlReady)
				{
				LaunchApplication (id);
				}
			}, GridChanged, RefreshApps);

		var configuration = DataDrivenConfigurationControllerArgs.FromResources (args, resources, ControllerId);
		Configuration = new DelegateDataDrivenConfigurationController (configuration, ApplyConfiguration, null, null);
		}

	private Feedback Current => Volatile.Read (ref _feedback);

	[EntityProperty (Id = "deviceInformation:manufacturer")]
	public string Manufacturer => "Roku";

	[EntityProperty (Id = "deviceInformation:model")]
	public string Model => ModelOf (Current);

	private static string ModelOf (Feedback f) => f.Model.Length == 0 ? "Roku Video Server V2" : f.Model;

	[EntityProperty (Id = "deviceInformation:uxCategory")]
	public string Category => "Video Server";

	[EntityProperty (Id = "onlineIndicator:isOnline")]
	public bool Online => Current.Online;

	[EntityProperty (Id = "readyIndicator:isReady")]
	public bool Ready => Current.Online;

	[EntityProperty (Id = "rokuControlReady", FriendlyName = "Roku Control Ready")]
	[EntityPropertyMetadata (Programmable = true)]
	public bool ControlReady => Current.ControlReady;

	[EntityProperty (Id = "devicePower:state")]
	public PowerState? Power => Current.Power;

	[EntityProperty (Id = "rokuPowerMode", FriendlyName = "Roku Power Mode")]
	public string RokuPowerMode => Current.PowerMode;

	[EntityProperty (Id = "detectedModel")]
	public string DetectedModel => Current.Model;

	[EntityProperty (Id = "selectedApp", FriendlyName = "Selected App")]
	[EntityPropertyMetadata (Programmable = true)]
	public string SelectedApp => Current.AppId;

	[EntityProperty (Id = "selectedAppName", FriendlyName = "Selected App Name")]
	[EntityPropertyMetadata (Programmable = true)]
	public string SelectedAppName => Current.AppName;

	[EntityProperty (Id = "nowPlayingApp", FriendlyName = "Now Playing App")]
	[EntityPropertyMetadata (Programmable = true)]
	public string NowPlayingApp => PlaybackApp (Current);

	private static string PlaybackApp (Feedback value) =>
		PlaybackState (value) is "Idle" or "Open" ? "" : value.AppName;

	[EntityProperty (Id = "nowPlayingState", FriendlyName = "Now Playing State")]
	[EntityPropertyMetadata (Programmable = true)]
	public string NowPlayingState => PlaybackState (Current);

	private static string PlaybackState (Feedback value) =>
		PanelFrame ("", value.AppId, value.AppName, value.Playback).State;

	[EntityCommand (Id = "refreshApps", FriendlyName = "Refresh Apps")]
	[EntityCommandMetadata (Programmable = true)]
	public void RefreshApps () => _session?.RequestApps ();

	[EntityProperty (Id = "appList")]
	public IDictionary<string, RokuApplication> AppList => Current.Apps;

	[EntityProperty (Id = "lastCommand")]
	public string LastCommand => Current.LastCommand;

	[EntityProperty (Id = "acceptedCommandCount")]
	public long AcceptedCommandCount => Current.AcceptedCommands;

	[EntityCommand (Id = "devicePower:on")]
	public void PowerOn () => Dispatch (session => RokuWake.RunAsync (
		async () =>
		{
			var identity = await session.Client.GetIdentityAsync (session.Token).ConfigureAwait (false);
			PublishIdentity (session, identity);
			return identity.PowerMode;
		},
		async () =>
		{
			await session.Client.SendKeyAsync (RokuKeyAction.Press, "Home", session.Token).ConfigureAwait (false);
			Accept (session, "Wake (Home)");
		},
		() => ConfirmAwakeAsync (session),
		() => Publish (session, state => state with { LastCommand = "Roku woke after Home without an HTTP acknowledgement." }),
		session.Token), "Wake (Home)", allowDuringLoss: true);

	private async Task<bool> ConfirmAwakeAsync (Session session)
		{
		using var deadline = CancellationTokenSource.CreateLinkedTokenSource (session.Token);
		deadline.CancelAfter (TimeSpan.FromSeconds (6));
		try
			{
			while (true)
				{
				await Task.Delay (TimeSpan.FromMilliseconds (450), deadline.Token).ConfigureAwait (false);
				RokuIdentity identity;
				try
					{
					identity = await session.Client.GetIdentityAsync (deadline.Token).ConfigureAwait (false);
					}
				catch (Exception error) when (!deadline.IsCancellationRequested && IsEcpFailure (error))
					{
					continue;
					}

				PublishIdentity (session, identity);
				if (identity.PowerMode == "PowerOn")
					{
					return true;
					}
				}
			}
		catch (OperationCanceledException) when (deadline.IsCancellationRequested && !session.Token.IsCancellationRequested)
			{
			return false;
			}
		}

	[EntityCommand (Id = "launchApplication", FriendlyName = "Launch Roku App")]
	[EntityCommandMetadata (Programmable = true)]
	public void LaunchApplication ([EntityParameter (FriendlyName = "Roku Application ID")] string id)
		{
		if (!RokuEcpClient.IsApplicationId (id))
			{
			throw new ArgumentException ("Enter a valid Roku application ID.", nameof (id));
			}

		Dispatch (async session =>
		{
			if (!Current.Apps.ContainsKey (id))
				{
				throw new InvalidOperationException ("That application is not in the Roku's installed app list.");
				}

			await session.Client.LaunchAsync (id, session.Token).ConfigureAwait (false);
			Accept (session, "Launch " + id);
		}, "Launch application");
		}

	private void SendKey (string key, CommandFunction action)
		{
		if (key is "Play" or "Fwd" or "Rev" or "Home")
			{
			lock (_lifecycle)
				{
				Monitor.Resume.Cancel ();
				}
			}

		var keyAction = action switch
			{
				CommandFunction.Pulse => RokuKeyAction.Press,
				CommandFunction.High => RokuKeyAction.Down,
				CommandFunction.Low => RokuKeyAction.Up,
				_ => throw new ArgumentOutOfRangeException (nameof (action))
				};
		string label = $"{key} ({keyAction})";
		Dispatch (async session =>
		{
			await session.Client.SendKeyAsync (keyAction, key, session.Token).ConfigureAwait (false);
			if (keyAction == RokuKeyAction.Down)
				{
				session.HeldKeys.Add (key);
				}
			else if (keyAction == RokuKeyAction.Up)
				{
				session.HeldKeys.Remove (key);
				}

			Accept (session, label);
		}, label, allowDuringLoss: keyAction == RokuKeyAction.Up);
		}

	private void Dispatch (Func<Session, Task> operation, string label, bool allowDuringLoss = false)
		{
		if (_session is { } session && !_disposed && (allowDuringLoss || !session.Availability.Enabled || Current.ControlReady))
			{
			_ = RunCommandAsync (session, operation, label, allowDuringLoss);
			}
		}

	private async Task RunCommandAsync (Session session, Func<Session, Task> operation, string label, bool allowDuringLoss)
		{
		try
			{
			await session.Gate.WaitAsync (session.Token).ConfigureAwait (false);
			try
				{
				if (_disposed || _session != session || (!allowDuringLoss && session.Availability.Enabled && !Current.ControlReady))
					{
					return;
					}

				await operation (session).ConfigureAwait (false);
				}
			finally
				{
				session.Gate.Release ();
				}
			}
		catch (Exception) when (session.Token.IsCancellationRequested)
			{
			}
		catch (Exception error) when (IsEcpFailure (error) || error is InvalidOperationException or ArgumentException)
			{
			string reason = error is RokuEcpException { Status: HttpStatusCode.Forbidden }
				 ? "Roku denied the request. Check Control by mobile apps on the Roku."
				 : error is RokuEcpException or InvalidOperationException
					  ? error.Message : "Roku ECP request did not complete.";
			Publish (session, state => state with { LastCommand = $"{label}: {reason}" });
			_logger.Warning ($"{label}: {reason}");
			}
		}

	private void Accept (Session session, string label) => Publish (session, state => state with
		{
		LastCommand = $"Roku accepted {label}.",
		AcceptedCommands = state.AcceptedCommands + 1
		});

	private async Task MonitorAsync (Session session)
		{
		try
			{
			await RokuPoll.RunAsync (session.Gate, phase => ReadPhaseAsync (session, phase),
				token => Task.Delay (TimeSpan.FromSeconds (3), token), session.Token).ConfigureAwait (false);
			}
		catch (Exception) when (session.Token.IsCancellationRequested)
			{
			}
		finally
			{
			await RetireAsync (session).ConfigureAwait (false);
			}
		}

	private static async Task RetireAsync (Session session)
		{
		await session.Gate.WaitAsync ().ConfigureAwait (false);
		try
			{
			using var release = new CancellationTokenSource (TimeSpan.FromSeconds (2));
			foreach (string key in session.HeldKeys)
				{
				try
					{
					await session.Client.SendKeyAsync (RokuKeyAction.Up, key, release.Token).ConfigureAwait (false);
					}
				catch (Exception error) when (IsEcpFailure (error))
					{
					if (release.IsCancellationRequested)
						{
						break;
						}
					}
				}

			await session.Timeline.ConfigureAwait (false);
			}
		finally
			{
			session.Client.Dispose ();
			session.Gate.Release ();
			}
		}

	private async Task<PollResult> ReadPhaseAsync (Session session, PollPhase phase)
		{
		if (_disposed || _session != session)
			{
			return PollResult.Stop;
			}

		try
			{
			switch (phase)
				{
				case PollPhase.Identity:
					var identity = await session.Client.GetIdentityAsync (session.Token).ConfigureAwait (false);
					PublishIdentity (session, identity);
					return RokuWake.Initial (identity.PowerMode) == WakePhase.SendHome ? PollResult.Asleep : PollResult.Success;

				case PollPhase.Presence:
					if (session.Probe is { } check &&
						await session.Client.HasMatchingDescriptionAsync (check.Serial, session.Token).ConfigureAwait (false))
						{
						ConfirmPresence (session, check.Epoch);
						}

					return PollResult.Success;

				case PollPhase.ActiveApp:
					var app = await session.Client.GetActiveAppAsync (session.Token).ConfigureAwait (false);
					var prior = Current;
					if (app != null && !string.IsNullOrEmpty (app.Id) &&
						(app.Id != prior.AppId || app.Name != prior.AppName) &&
						(!prior.Apps.TryGetValue (app.Id, out var known) || known.Name != app.Name))
						{
						session.RequestApps ();
						}
					Publish (session, state => state with
						{
						AppId = app?.Id ?? "",
						AppName = app?.Name ?? "",
						Playback = state.AppId == app?.Id ? state.Playback : RokuPlayback.Empty
						});
					session.Timeline = ReadTimelineAsync (session, app?.Id ?? "");
					return session.AppsRequested ? PollResult.RefreshDue : PollResult.Success;

				case PollPhase.InstalledApps:
					session.BeginAppsRead ();
					var apps = await session.Client.GetAppsAsync (session.Token).ConfigureAwait (false);
					var list = new Dictionary<string, RokuApplication> (StringComparer.Ordinal);
					foreach (var installed in apps)
						{
						list[installed.Id] = new RokuApplication (installed.Id, installed.Name);
						}

					lock (_lifecycle)
						{
						if (!_disposed && ReferenceEquals (_session, session))
							{
							var current = Current;
							bool notify = session.Inventory.Observe (list.Values.Select (item => (item.Id, item.Name)), out bool initial);
							if (notify || initial)
								{
								UpdateFeedback (current with { Apps = list });
								}
							if (notify)
								{
								FeedbackChanged (_inventoryChanged.Emit);
								}
							}
						}
					return PollResult.Success;

				default:
					throw new ArgumentOutOfRangeException (nameof (phase));
				}
			}
		catch (Exception error) when (IsEcpFailure (error) && !session.Token.IsCancellationRequested)
			{
			if (phase == PollPhase.Identity)
				{
				return IdentityMiss (session);
				}
			else if (phase == PollPhase.ActiveApp)
				{
				Interlocked.Increment (ref session._timelineGeneration);
				Publish (session, state => state with { Playback = RokuPlayback.Empty, AppId = "", AppName = "" });
				}

			else if (phase == PollPhase.InstalledApps)
				{
				session.RetryInventory ();
				}

			// A failed inventory read leaves a valid active app and timeline intact.
			return PollResult.Missed;
			}
		}

	private void PublishIdentity (Session session, RokuIdentity identity)
		{
		lock (_lifecycle)
			{
			if (_disposed || _session != session)
				{
				return;
				}
			// Poll, route/power-on, and post-wake confirmation all arrive here.
			session.Availability.Identity (identity.Serial);
			if (RokuWake.Initial (identity.PowerMode) == WakePhase.SendHome)
				{
				// A late response from the previous app must not restore its timeline.
				Interlocked.Increment (ref session._timelineGeneration);
				}

			UpdateFeedback (Current.WithPowerMode (identity.PowerMode) with
				{
				Online = true,
				ControlReady = true,
				Model = identity.Model,
				Serial = identity.Serial,
				Firmware = identity.Firmware,
				FindRemote = identity.FindRemote
				});
			}
		}

	private void Expire (Session session)
		{
		if (_disposed || _session != session)
			{
			return;
			}

		UpdateFeedback (Current with
			{
			Online = false,
			ControlReady = false,
			PowerMode = "",
			AppId = "",
			AppName = "",
			Playback = RokuPlayback.Empty
			});
		_logger.Warning ("The Roku is no longer responding to ECP identity checks.");
		}

	private PollResult IdentityMiss (Session session)
		{
		lock (_lifecycle)
			{
			if (_disposed || _session != session)
				{
				return PollResult.Stop;
				}

			Interlocked.Increment (ref session._timelineGeneration);
			session.Probe = session.Availability.Miss ();
			if (Current.ControlReady)
				{
				UpdateFeedback (Current with { ControlReady = false });
				}

			return session.Probe.HasValue ? PollResult.CheckPresence : PollResult.Missed;
			}
		}

	private void ConfirmPresence (Session session, int epoch)
		{
		lock (_lifecycle)
			{
			if (!_disposed && _session == session)
				{
				session.Availability.ConfirmPresence (epoch);
				}
			}
		}

	private static bool IsEcpFailure (Exception error) => error is HttpRequestException or IOException or XmlException or OperationCanceledException;

	private ConfigurationItemErrors? ApplyConfiguration (DataDrivenConfigurationController.ApplyConfigurationAction action,
		 string step, IDictionary<string, DriverEntityValue?> values)
		{
		Session? retired = null;
		try
			{
			return ApplySettings (action, step, values, ref retired);
			}
		finally
			{
			// Cancellation callbacks can re-enter this driver. Release the lifecycle guard first.
			retired?.Lifetime.Cancel ();
			}
		}

	private ConfigurationItemErrors? ApplySettings (DataDrivenConfigurationController.ApplyConfigurationAction action,
		 string step, IDictionary<string, DriverEntityValue?> values, ref Session? retired)
		{
		lock (_lifecycle)
			{
			if (_disposed)
				{
				return null;
				}

			if (action == DataDrivenConfigurationController.ApplyConfigurationAction.ClearValues)
				{
				_grid.Configure (false, 0);
				_routes.Clear (Monitor);
				DetachSession (out retired);
				return null;
				}

			string host = values.TryGetValue ("_Host_", out var value) && value.HasValue && value.Value.TryGetValue (out string address)
				 ? address?.Trim () ?? "" : _session?.Host ?? "";
			if (Uri.CheckHostName (host) == UriHostNameType.Unknown)
				{
				return new ConfigurationItemErrors (new Dictionary<string, string> { ["_Host_"] = "Enter a Roku IP address or hostname." }, null);
				}

			bool enabled = _session?.Availability.Enabled ?? false;
			if (values.TryGetValue ("EnableStableAvailability", out var option) && option.HasValue &&
				 !option.Value.TryGetValue (out enabled))
				{
				return new ConfigurationItemErrors (new Dictionary<string, string> { ["EnableStableAvailability"] = "Choose whether to protect availability." }, null);
				}

			var gridErrors = MediaGrid.AppGridConfiguration.Validate (_grid, values, out bool enableGrid, out int source);
			if (gridErrors != null)
				{
				return gridErrors;
				}

			var errors = _routes.Apply (values, Monitor);
			if (errors != null)
				{
				return errors;
				}

			_grid.Configure (enableGrid, source);
			_routes.ReportControl (Current.ControlReady);
			if (_session is { } active && string.Equals (active.Host, host, StringComparison.OrdinalIgnoreCase))
				{
				active.Availability.Enable (enabled);
				if (_grid.Enabled && Current.ControlReady)
					{
					_grid.Publish (Current.Apps.Values.Select (app => (app.Id, app.Name)));
					}

				return null;
				}

			var session = new Session (host, this);
			session.Availability.Enable (enabled);
			DetachSession (out retired);
			_session = session;
			_ = Task.Run (() => MonitorAsync (session));
			return null;
			}
		}

	private readonly MediaGrid.AppGridPublisher _grid;
	private string _lastGridStatus = "Disabled";

	[EntityProperty (Id = "appGridStatus")]
	public string AppGridStatus => _grid.Status;

	private void GridChanged () => FeedbackChanged (() =>
	{
		string status = AppGridStatus;
		if (status != _lastGridStatus)
			{
			string previous = _lastGridStatus;
			_lastGridStatus = status;
			NotifyPropertyChanged ("appGridStatus", new DriverEntityValue (previous), new DriverEntityValue (status));
			}
	});

	private void DetachSession (out Session? retired)
		{
		_grid.Withdraw ();
		retired = _session;
		_session = null;
		Monitor.Reset ();
		retired?.Availability.Stop ();

		UpdateFeedback (new Feedback ());
		}

	private void Publish (Session session, Func<Feedback, Feedback> update)
		{
		lock (_lifecycle)
			{
			if (!_disposed && ReferenceEquals (session, _session))
				{
				UpdateFeedback (update (Current));
				}
			}
		}

	private void UpdateFeedback (Feedback next)
		{
		var before = Current;
		if (!before.ControlReady && next.ControlReady)
			{
			_session?.RequestApps ();
			}
		Volatile.Write (ref _feedback, next);
		if (!next.ControlReady)
			{
			_grid.Withdraw ();
			}
		else if (_grid.Enabled && (!before.ControlReady || !ReferenceEquals (before.Apps, next.Apps)))
			{
			_grid.Publish (next.Apps.Values.Select (app => (app.Id, app.Name)));
			}

		_routes.ReportControl (next.ControlReady);
		PublishExtra (before, next);
		FeedbackChanged (() => NotifyFeedback (before, next));
		}

	private void NotifyFeedback (Feedback before, Feedback next)
		{
		NotifyPropertyChanged ("rokuControlReady", new DriverEntityValue (before.ControlReady), new DriverEntityValue (next.ControlReady));
		NotifyPropertyChanged ("onlineIndicator:isOnline", new DriverEntityValue (before.Online), new DriverEntityValue (next.Online));
		NotifyPropertyChanged ("readyIndicator:isReady", new DriverEntityValue (before.Online), new DriverEntityValue (next.Online));
		NotifyPropertyChanged ("devicePower:state", CreateValueForObject (before.Power), CreateValueForObject (next.Power));
		NotifyPropertyChanged ("rokuPowerMode", new DriverEntityValue (before.PowerMode), new DriverEntityValue (next.PowerMode));
		PublishMediaRoute (before, next);
		NotifyPropertyChanged ("detectedModel", new DriverEntityValue (before.Model), new DriverEntityValue (next.Model));
		NotifyPropertyChanged ("selectedApp", new DriverEntityValue (before.AppId), new DriverEntityValue (next.AppId));
		NotifyPropertyChanged ("selectedAppName", new DriverEntityValue (before.AppName), new DriverEntityValue (next.AppName));
		if (before.AppId != next.AppId || before.AppName != next.AppName || before.Playback.State != next.Playback.State || before.Playback.App != next.Playback.App)
			{
			var oldApp = PlaybackApp (before);
			var newApp = PlaybackApp (next);
			if (oldApp != newApp)
				{
				NotifyPropertyChanged ("nowPlayingApp", new DriverEntityValue (oldApp), new DriverEntityValue (newApp));
				}
			var oldState = PlaybackState (before);
			var newState = PlaybackState (next);
			if (oldState != newState)
				{
				NotifyPropertyChanged ("nowPlayingState", new DriverEntityValue (oldState), new DriverEntityValue (newState));
				}
			}
		NotifyPropertyChanged ("lastCommand", new DriverEntityValue (before.LastCommand), new DriverEntityValue (next.LastCommand));
		NotifyPropertyChanged ("acceptedCommandCount", new DriverEntityValue (before.AcceptedCommands), new DriverEntityValue (next.AcceptedCommands));
		if (!ReferenceEquals (before.Apps, next.Apps))
			{
			NotifyPropertyChanged ("appList", CreateValueForEntries (next.Apps));
			}
		}

	public override void Dispose ()
		{
		Session? retired;
		lock (_lifecycle)
			{
			if (_disposed)
				{
				return;
				}

			_disposed = true;
			_grid.Dispose ();
			_routes.Clear (Monitor);
			DetachSession (out retired);
			}

		retired?.Lifetime.Cancel ();
		base.Dispose ();
		}

	private sealed class Session
		{
		internal Session (string host, RokuPlayer owner)
			{
			Host = host;
			Client = new RokuEcpClient (host);
			Availability = new RokuAvailability (owner._lifecycle, () => owner.Expire (this));
			}

		internal string Host
			{
			get;
			}

		internal RokuEcpClient Client
			{
			get;
			}

		internal CancellationTokenSource Lifetime
			{
			get;
			} = new ();

		internal CancellationToken Token => Lifetime.Token;

		internal SemaphoreSlim Gate
			{
			get;
			} = new (1, 1);

		internal HashSet<string> HeldKeys
			{
			get;
			} = new (StringComparer.Ordinal);

		// Consume only once the ECP gate is held. A request during I/O survives.
		private int _requestApps = 2, _remaining;
		internal MediaGrid.ConfirmedInventory Inventory { get; } = new ();
		internal bool AppsRequested => Volatile.Read (ref _requestApps) != 0;
		internal void RequestApps () => Interlocked.Exchange (ref _requestApps, 2);
		internal void BeginAppsRead () => _remaining = Interlocked.Exchange (ref _requestApps, 0) - 1;
		internal void RetryInventory ()
			{
			if (_remaining > 0)
				{
				Interlocked.CompareExchange (ref _requestApps, _remaining, 0);
				}
			}

		internal (string Serial, int Epoch)? Probe { get; set; }
		internal Task Timeline { get; set; } = Task.CompletedTask;

		internal int _timelineGeneration;

		internal RokuAvailability Availability
			{
			get;
			}
		}

	internal sealed record Feedback
		{
		internal bool Online
			{
			get;
			init;
			}

		internal bool ControlReady
			{
			get;
			init;
			}

		internal string PowerMode
			{
			get;
			init;
			} = "";
		
		// The single HDMI source stays routed while the player is reachable in low power.
		internal bool HasRoute => Power == PowerState.On;

		internal Feedback WithPowerMode (string? mode) =>
			RokuWake.Initial (mode) == WakePhase.SendHome
				? this with { PowerMode = mode!, AppId = "", AppName = "", Playback = RokuPlayback.Empty }
				: this with { PowerMode = mode ?? "" };

		// Roku remains in control of its own idle sleep. ECP can still accept commands in that state.
		internal PowerState? Power => PowerMode switch
			{
				"PowerOn" or "Suspend" or "Standby" => PowerState.On,
				"PowerOff" => PowerState.Off,
				_ => null
				};

		internal string Serial
			{
			get;
			init;
			} = "";

		internal string Firmware
			{
			get;
			init;
			} = "";

		internal bool FindRemote
			{
			get;
			init;
			}

		internal RokuPlayback Playback
			{
			get;
			init;
			} = RokuPlayback.Empty;

		internal string Model
			{
			get;
			init;
			} = "";

		internal string AppId
			{
			get;
			init;
			} = "";

		internal string AppName
			{
			get;
			init;
			} = "";

		internal string LastCommand
			{
			get;
			init;
			} = "";

		internal long AcceptedCommands
			{
			get;
			init;
			}

		internal Dictionary<string, RokuApplication> Apps
			{
			get;
			init;
			} = new (StringComparer.Ordinal);
		}
	}
