using System;
using System.Runtime.InteropServices;

namespace AirPodsConnect {
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    class MMDeviceEnumerator {}

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceEnumerator {
        void EnumAudioEndpoints(int dataFlow, uint stateMask, out IntPtr devices);
        void GetDefaultAudioEndpoint(int dataFlow, int role, out IntPtr endpoint);
        void GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IMMDevice device);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDevice {
        void Activate(ref Guid iid, uint clsCtx, IntPtr activationParams, [MarshalAs(UnmanagedType.IUnknown)] out object iface);
        void OpenPropertyStore(uint access, out IntPtr store);
        void GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
        void GetState(out uint state);
    }

    [ComImport, Guid("2A07407E-6497-4A18-9787-32F79BD0D98F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDeviceTopology {
        void GetConnectorCount(out uint count);
        void GetConnector(uint index, out IConnector connector);
    }

    [ComImport, Guid("9C2C4058-23F5-41DE-877A-DF3AF236A09E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IConnector {
        void GetConnectorType(out int type);
        void GetDataFlow(out int flow);
        void ConnectTo(IntPtr other);
        void Disconnect();
        void IsConnected([MarshalAs(UnmanagedType.Bool)] out bool connected);
        void GetConnectedTo(out IntPtr other);
        void GetConnectorIdConnectedTo([MarshalAs(UnmanagedType.LPWStr)] out string id);
        void GetDeviceIdConnectedTo([MarshalAs(UnmanagedType.LPWStr)] out string id);
    }

    [StructLayout(LayoutKind.Sequential)]
    struct KsIdentifier {
        public Guid Set;
        public uint Id;
        public uint Flags;
    }

    [ComImport, Guid("28F54685-06FD-11D2-B27A-00A0C9223196"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IKsControl {
        [PreserveSig]
        int KsProperty(ref KsIdentifier property, uint propertyLength, IntPtr data, uint dataLength, out uint bytesReturned);
    }

    public static class BtAudio {
        public const uint Reconnect = 0;   // KSPROPERTY_ONESHOT_RECONNECT
        public const uint Disconnect = 1;  // KSPROPERTY_ONESHOT_DISCONNECT

        static readonly Guid KSPROPSETID_BtAudio = new Guid("7FA06C40-B8F6-4C7E-8556-E8C33A12E54D");

        static IMMDevice Open(string endpointId) {
            var enumerator = (IMMDeviceEnumerator)new MMDeviceEnumerator();
            IMMDevice device;
            enumerator.GetDevice(endpointId, out device);
            return device;
        }

        // DEVICE_STATE_*: 1 active, 2 disabled, 4 not present, 8 unplugged
        public static uint GetState(string endpointId) {
            uint state;
            Open(endpointId).GetState(out state);
            return state;
        }

        public static int Send(string endpointId, uint op) {
            Guid topologyIid = typeof(IDeviceTopology).GUID;
            object topology;
            Open(endpointId).Activate(ref topologyIid, 23 /* CLSCTX_ALL */, IntPtr.Zero, out topology);

            // The endpoint is wired to the Bluetooth audio driver's KS filter (Microsoft's
            // BthA2dp, or Intel Smart Sound on offload hardware); the property goes there.
            IConnector endpointConnector;
            string filterId;
            ((IDeviceTopology)topology).GetConnector(0, out endpointConnector);
            endpointConnector.GetDeviceIdConnectedTo(out filterId);

            Guid ksIid = typeof(IKsControl).GUID;
            object ks;
            Open(filterId).Activate(ref ksIid, 23 /* CLSCTX_ALL */, IntPtr.Zero, out ks);

            var property = new KsIdentifier { Set = KSPROPSETID_BtAudio, Id = op, Flags = 1 /* KSPROPERTY_TYPE_GET */ };
            uint returned;
            return ((IKsControl)ks).KsProperty(ref property, (uint)Marshal.SizeOf(property), IntPtr.Zero, 0, out returned);
        }
    }
}
