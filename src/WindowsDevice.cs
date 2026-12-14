using System;
using System.Runtime.InteropServices;
using System.Text;

namespace PlayParaXbox
{
    internal enum VirtualBus { None, ViGEm, Parsec }

    internal static class WindowsDevice
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct PropertyKey
        {
            public Guid Format;
            public uint Id;

            public PropertyKey(string format, uint id)
            {
                Format = new Guid(format);
                Id = id;
            }
        }

        private static readonly PropertyKey InstanceId = new PropertyKey("78c34fc8-104a-4aca-9ea4-524d52996e57", 256);
        private static readonly PropertyKey Service = new PropertyKey("a45c254e-df1c-4efd-8020-67d146a850e0", 6);
        private const uint StringProperty = 0x12;

        internal static bool IsXInputHidPath(string hidPath)
        {
            const string prefix = @"\\?\HID#";
            if (!hidPath.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                return false;

            int endOfHardwareId = hidPath.IndexOf('#', prefix.Length);
            return endOfHardwareId > prefix.Length
                && hidPath.IndexOf("&IG_", prefix.Length, endOfHardwareId - prefix.Length,
                    StringComparison.OrdinalIgnoreCase) >= 0;
        }

        internal static string GetInstanceId(string hidPath)
        {
            if (String.IsNullOrWhiteSpace(hidPath))
                return null;

            var buffer = new byte[512];
            var key = InstanceId;
            uint length = (uint)buffer.Length;
            uint type;
            if (CM_Get_Device_Interface_PropertyW(hidPath, ref key, out type, buffer, ref length, 0) != 0
                || type != StringProperty)
                return null;
            return ReadString(buffer, length);
        }

        internal static VirtualBus GetVirtualBus(string instanceId)
        {
            uint device;
            if (String.IsNullOrEmpty(instanceId) || CM_Locate_DevNodeW(out device, instanceId, 0) != 0)
                return VirtualBus.None;

            var buffer = new byte[512];
            var key = Service;
            uint type;
            uint parent;
            do
            {
                uint length = (uint)buffer.Length;
                if (CM_Get_DevNode_PropertyW(device, ref key, out type, buffer, ref length, 0) == 0
                    && type == StringProperty)
                {
                    string service = ReadString(buffer, length);
                    if (String.Equals(service, "ViGEmBus", StringComparison.OrdinalIgnoreCase))
                        return VirtualBus.ViGEm;
                    if (String.Equals(service, "parsecvusba", StringComparison.OrdinalIgnoreCase))
                        return VirtualBus.Parsec;
                }
                if (CM_Get_Parent(out parent, device, 0) != 0 || parent == device)
                    return VirtualBus.None;
                device = parent;
            } while (true);
        }

        private static string ReadString(byte[] buffer, uint length)
        {
            return Encoding.Unicode.GetString(buffer, 0, (int)length).TrimEnd('\0');
        }

        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern uint CM_Get_Device_Interface_PropertyW(string path, ref PropertyKey key,
            out uint type, [Out] byte[] buffer, ref uint length, uint flags);

        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern uint CM_Locate_DevNodeW(out uint device, string instance, uint flags);

        [DllImport("cfgmgr32.dll", ExactSpelling = true)]
        private static extern uint CM_Get_DevNode_PropertyW(uint device, ref PropertyKey key, out uint type,
            [Out] byte[] buffer, ref uint length, uint flags);

        [DllImport("cfgmgr32.dll", ExactSpelling = true)]
        private static extern uint CM_Get_Parent(out uint parent, uint device, uint flags);
    }
}
