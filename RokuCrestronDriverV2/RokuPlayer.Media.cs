using Crestron.DeviceDrivers.SDK.EntityModel.Attributes;

namespace RokuCrestronDriverV2;

public sealed partial class RokuPlayer
	{
	private const string SOURCE = "roku";
	private const string HDMI = "hdmiOut";
	private static readonly Content[] _signal = [Content.Audio, Content.StereoAudio, Content.Video];
	private readonly Dictionary<string, Node> _nodes = new () { [SOURCE] = new ("Roku", _signal), [HDMI] = new ("HDMI Output", _signal) };
	private readonly Dictionary<string, Connector> _connectors = new () { ["hdmiOutConnector"] = new ("HDMI Output", HDMI, _signal) };
	private readonly Dictionary<string, AvailableRoute> _available = new () { [HDMI] = new ([SOURCE], [SOURCE]) };
	private readonly Dictionary<string, ActiveRoute> _active = new () { [HDMI] = new (SOURCE, SOURCE) };
	private readonly Dictionary<string, ActiveRoute> _inactive = new () { [HDMI] = new (null, null) };

	[EntityProperty (Id = "mediaDevice:nodes")]
	public IDictionary<string, Node> Nodes => _nodes;

	[EntityProperty (Id = "mediaDevice:connectors")]
	public IDictionary<string, Connector> Connectors => _connectors;

	[EntityProperty (Id = "mediaDevice:availableRoutes")]
	public IDictionary<string, AvailableRoute> AvailableRoutes => _available;

	[EntityProperty (Id = "mediaDevice:activeRoutes")]
	public IDictionary<string, ActiveRoute> ActiveRoutes => GetActiveRoutes (Current);

	private Dictionary<string, ActiveRoute> GetActiveRoutes (Feedback feedback) =>
		 feedback.HasRoute ? _active : _inactive;

	private void PublishMediaRoute (Feedback before, Feedback next)
		{
		var previous = GetActiveRoutes (before);
		var current = GetActiveRoutes (next);
		if (!ReferenceEquals (previous, current))
			{
			NotifyPropertyChanged ("mediaDevice:activeRoutes", CreateValueForEntries (previous), CreateValueForEntries (current));
			}
		}

	[EntityCommand (Id = "mediaDevice:route")]
	public void Route ([EntityParameter] IDictionary<string, ActiveRoute> routes)
		{
		if (routes is null || routes.Count != 1 || !routes.TryGetValue (HDMI, out var route) || route is null ||
			 (route.Audio is not null && route.Audio != SOURCE) || (route.Video is not null && route.Video != SOURCE))
			{
			throw new ArgumentException ("The only available route is Roku to HDMI Output.", nameof (routes));
			}

		if (route.Audio is not null || route.Video is not null)
			{
			PowerOn ();
			}
		}

	[EntityCommand (Id = "menuButton:up")]
	public void Up ([EntityParameter] CommandFunction action) => SendKey ("Up", action);

	[EntityCommand (Id = "menuButton:down")]
	public void Down ([EntityParameter] CommandFunction action) => SendKey ("Down", action);

	[EntityCommand (Id = "menuButton:left")]
	public void Left ([EntityParameter] CommandFunction action) => SendKey ("Left", action);

	[EntityCommand (Id = "menuButton:right")]
	public void Right ([EntityParameter] CommandFunction action) => SendKey ("Right", action);

	[EntityCommand (Id = "menuButton:select")]
	public void Select ([EntityParameter] CommandFunction action) => SendKey ("Select", action);

	[EntityCommand (Id = "menuButton:back")]
	public void Back ([EntityParameter] CommandFunction action) => SendKey ("Back", action);

	[EntityCommand (Id = "menuButton:exit")]
	public void Exit ([EntityParameter] CommandFunction action) => Back (action);

	[EntityCommand (Id = "menuButton:menu")]
	public void Menu ([EntityParameter] CommandFunction action) => Back (action);

	[EntityCommand (Id = "menuButton:info")]
	public void Info ([EntityParameter] CommandFunction action) => SendKey ("Info", action);

	[EntityCommand (Id = "menuButton:home")]
	public void Home ([EntityParameter] CommandFunction action) => SendKey ("Home", action);

	[EntityCommand (Id = "mediaMenuButton:guide")]
	public void Guide ([EntityParameter] CommandFunction action) => Home (action);

	[EntityCommand (Id = "mediaPlayback:play")]
	public void Play ([EntityParameter] CommandFunction action) => SendPlaybackCommand (action, "pause", "Play");

	[EntityCommand (Id = "mediaPlayback:pause")]
	public void Pause ([EntityParameter] CommandFunction action) => SendPlaybackCommand (action, "play", "Pause");

	[EntityCommand (Id = "mediaPlayback:playPause")]
	public void PlayPause ([EntityParameter] CommandFunction action) => SendKey ("Play", action);

	[EntityCommand (Id = "mediaPlayback:forwardScan")]
	public void FastForward ([EntityParameter] CommandFunction action) => SendKey ("Fwd", action);

	[EntityCommand (Id = "mediaPlayback:reverseScan")]
	public void Rewind ([EntityParameter] CommandFunction action) => SendKey ("Rev", action);

	[EntityCommand (Id = "mediaPlayback:reverseSkip")]
	public void InstantReplay ([EntityParameter] CommandFunction action) => SendKey ("InstantReplay", action);

	private void SendPlaybackCommand (CommandFunction action, string stateToToggle, string label)
		{
		if (action is not (CommandFunction.Pulse or CommandFunction.High))
			{
			return;
			}

		Dispatch (async session =>
		{
			var policy = Monitor.Resume;
			long ticket = 0;
			if (stateToToggle == "play")
				{
				ticket = await policy.BeforePauseAsync (session.Token).ConfigureAwait (false);
				}
			else
				{
				policy.Cancel ();
				}

			bool sent = false;
			try
				{
				var fresh = await session.Client.GetPlaybackAsync (session.Token).ConfigureAwait (false);
				if (fresh.State != stateToToggle)
					{
					return;
					}

				if (ticket != 0 && (!fresh.CanPause (Current.AppId) || fresh.Duration != Current.Playback.Duration))
					{
					policy.Cancel ();
					}

				await session.Client.SendKeyAsync (RokuKeyAction.Press, "Play", session.Token).ConfigureAwait (false);
				sent = true;
				Accept (session, label);
				}
			finally
				{
				policy.CompletePause (ticket, sent);
				}
		}, label);
		}

	[EntityDataType (Id = "crestron:CommandFunction")]
	public enum CommandFunction
		{
		Pulse, High, Low
		}

	[EntityDataType (Id = "devicePower:State")]
	public enum PowerState
		{
		Off, PoweringOn, On, PoweringOff
		}

	[EntityDataType (Id = "mediaDevice:ContentAttribute")]
	public enum Content
		{
		Audio, StereoAudio, Video
		}

	[EntityDataType (Id = "mediaDevice:ConnectorType")]
	public enum ConnectorType
		{
		Hdmi
		}

	[EntityDataType (Id = "mediaDevice:Node")]
	public sealed class Node (string name, ICollection<Content> attributes)
		{
		[EntityProperty]
		public string Name
			{
			get;
			} = name;

		[EntityProperty]
		public ICollection<Content> ContentAttributes
			{
			get;
			} = attributes;
		}

	[EntityDataType (Id = "mediaDevice:Connector")]
	public sealed class Connector (string name, string node, ICollection<Content> attributes)
		{
		[EntityProperty]
		public string Name
			{
			get;
			} = name;

		[EntityProperty]
		public string Node
			{
			get;
			} = node;

		[EntityProperty]
		public string Group => "hdmiOutJack";

		[EntityProperty]
		public ICollection<Content> ContentAttributes
			{
			get;
			} = attributes;

		[EntityProperty]
		public ConnectorType Type => ConnectorType.Hdmi;
		}

	[EntityDataType (Id = "mediaDevice:AvailableRoute")]
	public sealed class AvailableRoute (ICollection<string> audioSources, ICollection<string> videoSources)
		{
		[EntityProperty]
		public ICollection<string> AudioSources
			{
			get;
			} = audioSources;

		[EntityProperty]
		public ICollection<string> VideoSources
			{
			get;
			} = videoSources;

		[EntityProperty]
		public bool PermanentlyActive => false;
		}

	[EntityDataType (Id = "mediaDevice:ActiveRoute")]
	public sealed class ActiveRoute (string? audio, string? video)
		{
		[EntityProperty]
		public string? Audio
			{
			get;
			} = audio;

		[EntityProperty]
		public string? Video
			{
			get;
			} = video;
		}
	}