using System;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace TSN.PowerGuard.Net
{
    internal sealed class WlanMemoryHandle : SafeHandleZeroOrMinusOneIsInvalid
    {
        public WlanMemoryHandle() : base(true) { }



        protected override bool ReleaseHandle()
        {
            NativeMethods.WlanFreeMemory(handle);
            return true;
        }

        internal int ReadInt32(int offset) => Marshal.ReadInt32(handle, offset);
        internal Guid ReadGuid(int offset) => Marshal.PtrToStructure<Guid>(IntPtr.Add(handle, offset));
        internal string ReadString(int offset) => Marshal.PtrToStringUni(IntPtr.Add(handle, offset));
        internal byte[] ReadBytes(int offset, int count)
        {
            var buffer = new byte[count];
            Marshal.Copy(IntPtr.Add(handle, offset), buffer, 0, count);
            return buffer;
        }
        internal T ReadStructure<T>(int offset) where T : struct => Marshal.PtrToStructure<T>(IntPtr.Add(handle, offset));
    }
}