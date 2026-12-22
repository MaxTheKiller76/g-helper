using System.Net.NetworkInformation;
using System.Runtime.InteropServices;

namespace GHelper.Battery;

internal static class WifiProfile
{
    // Match the Windows profile to its adapter, even when a VPN is the default route.
    // Errors propagate so the caller can distinguish lookup failure from disconnection.
    internal static string? ReadConnectedName()
    {
        var wifi = NetworkInterface.GetAllNetworkInterfaces()
            .Where(n => n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211
                        && n.OperationalStatus == OperationalStatus.Up)
            .Select(n => Guid.Parse(n.Id)).ToHashSet();
        if (wifi.Count == 0) return null;

        var manager = (INetworkListManager)new NetworkListManager();
        IEnumNetworkConnections? connections = null;
        try
        {
            connections = manager.GetNetworkConnections();
            while (true)
            {
                connections.Next(1, out var connection, out uint fetched);
                if (fetched == 0) return null;
                INetwork? network = null;
                try
                {
                    if (!connection.IsConnected() || !wifi.Contains(connection.GetAdapterId())) continue;
                    network = connection.GetNetwork();
                    return network.GetName();
                }
                finally
                {
                    if (network != null) Marshal.ReleaseComObject(network);
                    Marshal.ReleaseComObject(connection);
                }
            }
        }
        finally
        {
            if (connections != null) Marshal.ReleaseComObject(connections);
            Marshal.ReleaseComObject(manager);
        }
    }

    // netlistmgr.h vtable order. GetAdapterId returns a native GUID that IDispatch
    // cannot marshal through dynamic invocation.
    [ComImport, Guid("DCB00C01-570F-4A9B-8D69-199FDBA5723B")]
    private class NetworkListManager { }

    [ComImport, Guid("DCB00000-570F-4A9B-8D69-199FDBA5723B"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
    private interface INetworkListManager
    {
        object GetNetworks(int flags);
        INetwork GetNetwork(Guid id);
        IEnumNetworkConnections GetNetworkConnections();
    }

    [ComImport, Guid("DCB00006-570F-4A9B-8D69-199FDBA5723B"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
    private interface IEnumNetworkConnections
    {
        object GetEnumerator();
        void Next(uint count, out INetworkConnection connection, out uint fetched);
    }

    [ComImport, Guid("DCB00005-570F-4A9B-8D69-199FDBA5723B"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
    private interface INetworkConnection
    {
        INetwork GetNetwork();
        [return: MarshalAs(UnmanagedType.VariantBool)] bool IsConnectedToInternet();
        [return: MarshalAs(UnmanagedType.VariantBool)] bool IsConnected();
        int GetConnectivity();
        Guid GetConnectionId();
        Guid GetAdapterId();
    }

    [ComImport, Guid("DCB00002-570F-4A9B-8D69-199FDBA5723B"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
    private interface INetwork
    {
        [return: MarshalAs(UnmanagedType.BStr)] string GetName();
    }
}
