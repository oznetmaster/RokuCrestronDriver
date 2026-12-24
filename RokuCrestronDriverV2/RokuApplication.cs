// Copyright (c) 2026 Neil Colvin. MIT with Commons Clause. See LICENSE.
global using Roku.Ecp;

using Crestron.DeviceDrivers.SDK.EntityModel.Attributes;

namespace RokuCrestronDriverV2;

internal static class RokuPlaybackPolicy
	{
	internal static bool CanPause (this RokuPlayback value, string app) =>
		value.State == "play" && !value.Live && value.ConfirmedNonLive && app.Length != 0 && value.App == app;
	}

[EntityDataType (Id = "roku:Application")]
public sealed class RokuApplication (string id, string name)
	{
	[EntityProperty]
	public string Id
		{
		get;
		} = id;

	[EntityProperty]
	public string Name
		{
		get;
		} = name;
	}