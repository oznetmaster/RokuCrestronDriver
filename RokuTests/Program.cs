// Copyright (c) 2026 Neil Colvin. MIT with Commons Clause. See LICENSE.
using System.Net;
using System.Net.Http;

using Roku.Ecp;
using RokuCrestronDriverV2;

int count = 0;
void Check (bool ok, string name)
	{
	if (!ok)
		{
		throw new Exception (name);
		}

	count++;
	Console.WriteLine ("ok " + name);
	}

async Task Reject<T> (Func<Task> fn, string name) where T : Exception
	{
	try
		{
		await fn ();
		}
	catch (T)
		{
		Check (true, name);
		return;
		}

	throw new Exception (name);
	}

foreach (var test in new[] { ("play", "false", true), ("pause", "false", false), ("play", "true", false), ("play", "", false), ("none", "false", false) })
	{
	var sample = RokuPlayback.From (System.Xml.Linq.XElement.Parse ($"<player state='{test.Item1}'><plugin id='12'/><is_live>{test.Item2}</is_live></player>"));
	Check (sample.CanPause ("12") == test.Item3 && !sample.CanPause ("13"), "auto pause " + test.Item1 + " / " + test.Item2);
	}

var mock = new FakeHttp ();
using var client = new RokuEcpClient ("example.invalid", mock);
var ct = CancellationToken.None;
mock.Xml = "<device-info><model-name>Express</model-name><power-mode>PowerOn</power-mode><software-version>15</software-version><software-build>333</software-build><serial-number>ABC</serial-number><supports-find-remote>true</supports-find-remote></device-info>";
var device = await client.GetIdentityAsync (ct);
Check (device.Serial == "ABC" && device.Model == "Express" && device.Firmware == "15 333" && device.FindRemote && mock.Last == "GET /query/device-info", "identity and find remote");
mock.Xml = "<device-info><model-name>Old</model-name></device-info>";
Check (!(await client.GetIdentityAsync (ct)).FindRemote, "absent capability");
mock.Xml = "<apps><app id='12'>One</app><app id='?'>Bad</app><app id='22'> </app></apps>";
Check ((await client.GetAppsAsync (ct)).Single ().Id == "12", "app filter");
mock.Xml = "<player state='PLAY'><position>123 ms</position><duration>456</duration><is_live>true</is_live><plugin id='12'/></player>";
Check ((await client.GetPlaybackAsync (ct)) == new RokuPlayback ("play", 123, 456, true, "12") && mock.Last == "GET /query/media-player", "live and playback");
mock.Xml = "<player state='pause'><position>-5</position></player>";
Check ((await client.GetPlaybackAsync (ct)) == new RokuPlayback ("pause", -1, -1, false, ""), "unknown times");
foreach (var xml in new[] { "<player state='close'/>", "<player state='stop'/>", "<player state='play' error='true'/>" })
	{
	mock.Xml = xml;
	Check ((await client.GetPlaybackAsync (ct)) == RokuPlayback.Empty, xml);
	}

mock.Xml = "<unexpected/>";
await Reject<InvalidDataException> (() => client.GetPlaybackAsync (ct), "unexpected root");
mock.Xml = "<player>";
await Reject<System.Xml.XmlException> (() => client.GetPlaybackAsync (ct), "malformed XML");
mock.Log.Clear ();
foreach (var action in new[] { RokuKeyAction.Down, RokuKeyAction.Up, RokuKeyAction.Press })
	{
	await client.SendKeyAsync (action, "Search", ct);
	}

Check (string.Join (",", mock.Log) == "POST /keydown/Search,POST /keyup/Search,POST /keypress/Search", "press hold release");
mock.Log.Clear ();
await client.TypeAsync ("A /\U0001F600", ct);
Check (string.Join (",", mock.Log) == "POST /keypress/Lit_A,POST /keypress/Lit_%20,POST /keypress/Lit_%2F,POST /keypress/Lit_%F0%9F%98%80", "Unicode and escaping " + string.Join (",", mock.Log));
await Reject<ArgumentException> (() => client.TypeAsync ("hello\n", ct), "controls");
await Reject<ArgumentException> (() => client.TypeAsync ("hello\uD800", ct), "unpaired surrogate");
await Reject<ArgumentException> (() => client.TypeAsync (new string ('a', 129), ct), "oversize");
Check (mock.Log.Count == 4, "no partial sends");
await client.LaunchContentAsync ("12", "a/b ?&", "movie", ct);
Check (mock.Last == "POST /launch/12?contentId=a%2Fb%20%3F%26&mediaType=movie", "deep link");
await Reject<ArgumentException> (() => client.LaunchContentAsync ("../x", "1", "movie", ct), "invalid id");
mock.Status = HttpStatusCode.Forbidden;
try
	{
	await client.LaunchContentAsync ("12", "private", "movie", ct);
	throw new Exception ("HTTP error ignored");
	}
catch (RokuEcpException ex)
	{
	Check (!ex.Message.Contains ("private") && ex.Status == mock.Status, "HTTP error redaction");
	}

mock.Wait = true;
using var stop = new CancellationTokenSource (50);
await Reject<OperationCanceledException> (() => client.GetPlaybackAsync (stop.Token), "cancellation");
var item = new RokuPlayback ("play", 37500, 74000, false, "12");
var frame = RokuPlayer.PanelFrame ("ROKU.lan", "12", "Netflix", item);
Check (frame.App == "Netflix" && frame.State == "Playing" && frame.Percent == 50 && frame.Source == "roku:roku.lan", "panel name and clock");
Check (RokuPlayer.PanelFrame ("example.invalid", "12", "Netflix", item with { Live = true }).Time == "", "hide live timeline");
Check (RokuPlayer.PanelFrame ("example.invalid", "12", "Netflix", item with { Position = -1 }).Time == "", "missing position");
Check (RokuPlayer.PanelFrame ("example.invalid", "12", "Netflix", item with { Duration = -1 }).Time == "", "missing duration");
Check (RokuPlayer.PanelFrame ("example.invalid", "42", "Other", item).State == "Idle", "old player suppressed");
Check (RokuPlayer.PanelFrame ("example.invalid", "12", "Netflix", RokuPlayback.Empty).State == "Open", "app without timeline");
Check (RokuPlayer.PanelFrame ("example.invalid", "12", "Netflix", item with { State = "pause" }).State == "Paused", "pause");
Check (RokuPlayer.PanelFrame ("example.invalid", "12", "Netflix", item with { State = "buffer" }).State == "Buffering", "buffer");
Check (frame.Encode ().Length > 0, "panel encoding");
mock.Wait = false;
mock.Status = HttpStatusCode.OK;
mock.Xml = "<root xmlns='urn:schemas-upnp-org:device-1-0'><device><deviceType>urn:roku-com:device:player:1-0</deviceType><serialNumber>ABC</serialNumber></device></root>";
Check (await client.HasMatchingDescriptionAsync ("abc", ct) && mock.Last == "GET /", "match configured serial");
Check (!await client.HasMatchingDescriptionAsync ("absent", ct), "wrong serial rejected");
Check (!await client.HasMatchingDescriptionAsync ("", ct), "no serial rejected");
mock.Xml = mock.Xml.Replace ("roku-com:device:player", "test:device:player");
Check (!await client.HasMatchingDescriptionAsync ("ABC", ct), "wrong device type rejected");
int expired = 0;
var gate = new object ();
var a = new RokuAvailability (gate, () => Interlocked.Increment (ref expired));
a.Identity ("ABC");
a.Miss ();
Check (!a.ControlReady && expired == 0, "first miss");
a.Identity ("ABC");
a.Miss ();
Check (expired == 0, "success between misses resets counter");
a.Miss ();
a.Miss ();
Check (expired == 1, "legacy mode expires once after two misses");
a.Enable (true);
Check (!a.Miss ().HasValue, "cannot announce on startup or after expiry");
a.Identity ("ABC");
var old = a.Miss ()!.Value;
Check (!a.ControlReady && old.Serial == "ABC" && expired == 1, "instant control loss and held route");
a.Identity ("ABC");
Check (a.ControlReady, "identity restores control");
a.Miss ();
a.Enable (false);
Check (expired == 1, "disable after one miss retains legacy tolerance");
a.Miss ();
Check (expired == 2, "legacy second miss after disable");
a.Enable (true);
a.Identity ("ABC");
a.Miss ();
a.Miss ();
a.Enable (false);
Check (expired == 3, "disable after two misses releases hold");
a.Enable (true);
a.Identity ("ABC");
a.Miss ();
a.ConfirmPresence (old.Epoch);
var b = new RokuAvailability (gate, () => Interlocked.Increment (ref expired));
b.Enable (true);
b.Identity ("XYZ");
var present = b.Miss ()!.Value;
b.ConfirmPresence (present.Epoch);
var c = new RokuAvailability (gate, () => Interlocked.Increment (ref expired));
c.Enable (true);
c.Identity ("XYZ");
c.Miss ();
c.Stop ();
var d = new RokuAvailability (gate, () => Interlocked.Increment (ref expired));
d.Enable (true);
d.Identity ("XYZ");
d.Miss ();
d.Identity ("XYZ");
await Task.Delay (5500);
lock (gate)
	{
	a.Miss ();
	Check (expired == 3, "repeated failure stays held");
	}

await Task.Delay (5350);
lock (gate)
	{
	Check (expired == 4 && a.Miss () == null, "stale evidence and repeated failures do not shift expiry");
	Check (!b.ControlReady && b.Miss ().HasValue, "matching presence sustains availability only");
	Check (d.ControlReady, "recovery cancels expiry");
	b.Stop ();
	d.Stop ();
	}

await StateTests.RunAsync (Check);
{
	var noticeType = typeof (RokuPlayer).GetNestedType ("InventoryEvent", System.Reflection.BindingFlags.NonPublic);
	var notice = (Crestron.DeviceDrivers.SDK.EntityModel.EventInstance)Activator.CreateInstance (noticeType, true);
	int notifications = 0;
	var unsubscribe = notice.Subscribe (new object (), ev => notifications++, null);
	var emit = noticeType.GetMethod ("Emit", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
	emit.Invoke (notice, null);
	unsubscribe ();
	emit.Invoke (notice, null);
	Check (notifications == 1, "Home app list subscriber and unsubscribe");
	var inventoryEvents = new MediaGrid.ConfirmedInventory ();
	Check (!inventoryEvents.Observe ([("a", "Alpha"), ("b", "Beta")], out bool firstList) && firstList, "baseline without event");
	Check (!inventoryEvents.Observe ([("b", "Beta"), ("a", "Alpha")], out _), "reorder or reconnect is silent");
	Check (inventoryEvents.Observe ([("b", "Beta"), ("a", "Alpha"), ("c", "Gamma")], out _), "app installation event");
	Check (inventoryEvents.Observe ([("b", "Beta"), ("a", "Alpha"), ("c", "New")], out _), "app rename event");
	Check (inventoryEvents.Observe ([("b", "Beta"), ("a", "Alpha")], out _), "app removal event");
	Check (!inventoryEvents.Observe ([("b", "Beta"), ("a", "Alpha")], out _), "repeat list is silent");
}
using (var gridService = new MediaGrid.AppGridPublisher ("roku", _ => { }, () => { }))
	{
	var options = new Dictionary<string, Crestron.DeviceDrivers.EntityModel.Data.DriverEntityValue?> ();
	options["HomeMediaSourceId"] = new Crestron.DeviceDrivers.EntityModel.Data.DriverEntityValue ("123");
	Check (MediaGrid.AppGridConfiguration.Validate (gridService, options, out bool optIn, out int sourceId) == null && !optIn && sourceId == 123, "existing source defaults to no grid");
	gridService.Configure (optIn, sourceId);
	options.Clear ();
	options["EnableAppGrid"] = new Crestron.DeviceDrivers.EntityModel.Data.DriverEntityValue (true);
	Check (MediaGrid.AppGridConfiguration.Validate (gridService, options, out optIn, out sourceId) == null && optIn && sourceId == 123, "explicit grid opt-in uses existing source");
	gridService.Configure (optIn, sourceId);
	options.Clear ();
	Check (MediaGrid.AppGridConfiguration.Validate (gridService, options, out optIn, out sourceId) == null && optIn && sourceId == 123, "unrelated edit preserves opt-in");
	options["HomeMediaSourceId"] = new Crestron.DeviceDrivers.EntityModel.Data.DriverEntityValue ("0");
	Check (MediaGrid.AppGridConfiguration.Validate (gridService, options, out _, out _) != null && gridService.Source == 123, "reject missing source without changing live assignment");
	options["EnableAppGrid"] = new Crestron.DeviceDrivers.EntityModel.Data.DriverEntityValue (false);
	Check (MediaGrid.AppGridConfiguration.Validate (gridService, options, out optIn, out _) == null && !optIn, "disable without source");
	}

Console.WriteLine ("Roku passed " + count);
class FakeHttp : HttpMessageHandler
	{
	public List<string> Log = new ();
	public string Xml = "<apps/>";

	public string Last => Log.Last ();

	public HttpStatusCode Status = HttpStatusCode.OK;
	public bool Wait;

	protected override async Task<HttpResponseMessage> SendAsync (HttpRequestMessage req, CancellationToken token)
		{
		if (req.RequestUri.Host != "example.invalid" || req.RequestUri.Port != 8060)
			{
			throw new Exception ("target");
			}

		if (Wait)
			{
			await Task.Delay (-1, token);
			}

		Log.Add (req.Method + " " + req.RequestUri.PathAndQuery);
		return new HttpResponseMessage (Status) { Content = new StringContent (Xml) };
		}
	}