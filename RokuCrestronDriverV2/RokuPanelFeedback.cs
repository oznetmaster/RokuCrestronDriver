// Copyright (c) 2026 Neil Colvin. MIT with Commons Clause. See LICENSE.
using System.Net;
using System.Net.Sockets;

using MediaFeedback;
namespace RokuCrestronDriverV2;

public sealed partial class RokuPlayer
	{
	// Reuse the ECP poll. The panel never issues a player query or trusts a device-supplied URL.
	internal static Playback PanelFrame (string host, string id, string app, RokuPlayback value)
		{
		var frame = new Playback { Source = "roku:" + host.Trim ().ToLowerInvariant (), State = "Idle" };
		if (string.IsNullOrWhiteSpace (id) ||
			 (value.App.Length != 0 && value.App != id))
			{
			return frame;
			}

		frame.AppId = id;
		frame.App = app;
		frame.State = value.State switch
			{
				"play" => "Playing",
				"pause" => "Paused",
				"buffer" or "buffering" => "Buffering",
				"forward" or "rewind" => "Seeking",
				_ => "Open"
				};
		if (frame.State != "Open")
			{
			if (value.Live)
				{
				frame.Detail = "Live";
				}
			else if (value.Duration >= 1000 && value.Duration / 1000 <= int.MaxValue && value.Position >= 0)
				{
				frame.Duration = (int)(value.Duration / 1000);
				frame.Elapsed = (int)(Math.Min (value.Position, value.Duration) / 1000);
				}
			}

		frame.Normalize ();
		return frame;
		}

	private static void SendPlayback (string host, string id, string app, RokuPlayback value)
		{
		try
			{
			byte[] payload = PanelFrame (host, id, app, value).Encode ();
			using var socket = new UdpClient (AddressFamily.InterNetwork);
			socket.Send (payload, payload.Length, new IPEndPoint (IPAddress.Loopback, Playback.PORT));
			}
		catch (Exception ex) when (ex is SocketException or IOException or ArgumentException or
			 System.Runtime.Serialization.SerializationException or InvalidOperationException or System.Security.SecurityException)
			{
			}
		}
	}