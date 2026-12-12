using System;
using Microsoft.Win32.SafeHandles;

namespace TSN.PowerGuard.Net
{
    internal sealed class WlanClientHandle : SafeHandleZeroOrMinusOneIsInvalid
    {
        public WlanClientHandle() : base(true) { }



        protected override bool ReleaseHandle() => NativeMethods.WlanCloseHandle(handle, IntPtr.Zero) == 0;
    }
}