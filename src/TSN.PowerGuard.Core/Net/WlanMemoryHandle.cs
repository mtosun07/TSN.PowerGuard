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
    }
}