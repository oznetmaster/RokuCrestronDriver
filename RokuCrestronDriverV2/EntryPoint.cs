using Crestron.DeviceDrivers.EntityModel;
using Crestron.DeviceDrivers.SDK;
using Crestron.DeviceDrivers.SDK.EntityModel;
using Crestron.DeviceDrivers.SDK.EntityModel.Attributes;

[assembly: DriverAssemblyEntryPoint (typeof (RokuCrestronDriverV2.EntryPoint))]

namespace RokuCrestronDriverV2;

public sealed class EntryPoint : DriverAssemblyEntryPoint
	{
	public override DriverController CreateDriverControllerInstance (DriverControllerCreationArgs args)
		{
		var resources = DriverImplementationResources.FromCreationArgs (args, typeof (EntryPoint));
		var player = new RokuPlayer (args, resources);
		return new DispatchingDeviceController (new ConfigurableDriverEntity (player.ControllerId, player, player.Configuration), args, null);
		}
	}