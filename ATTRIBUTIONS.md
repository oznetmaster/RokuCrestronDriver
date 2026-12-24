# Attributions

The driver implements Roku External Control Protocol (ECP) using Roku's protocol documentation.

- https://developer.roku.com/dev/docs/external-control-api
- The archived VideoServer_Roku_Premiere-4620X_IP.pkg was a protocol and behavior reference only: https://github.com/UWIT-CTS-Software/CFM_Code/blob/8cf10695a05ae5866a2e7d418fbaad6a0735bed8/EERB/EERB%20207%20%28no%20archive.zip%29/DriverFiles/VideoServer_Roku_Premiere-4620X_IP.pkg

The native driver uses the Crestron Device Drivers SDK and .NET Framework references. These are supplied by the host and are not merged into the payload. The driver merges the independent MIT-licensed RokuEcpClient. Its license and protocol references are included in the package notices.
