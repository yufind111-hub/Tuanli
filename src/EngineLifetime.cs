using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Tuanli {
    // A private Windows job also releases the CPU model if the user ends the
    // desktop process in Task Manager. Only this instance's child is assigned.
    internal sealed class EngineLifetime : IDisposable {
        [StructLayout(LayoutKind.Sequential)]
        struct ExtendedLimits {
            public long ProcessTime, JobTime;
            public uint Flags;
            public UIntPtr WorkingSetMin, WorkingSetMax;
            public uint ProcessCount;
            public UIntPtr Affinity;
            public uint Priority, Scheduling;
            public ulong Reads,Writes,Other,ReadBytes,WrittenBytes,OtherBytes;
            public UIntPtr ProcessMemory, JobMemory, ProcessPeak, JobPeak;
        }
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]
        static extern SafeFileHandle CreateJobObject(IntPtr attributes,string name);
        [DllImport("kernel32.dll")]
        static extern bool SetInformationJobObject(SafeFileHandle job,int kind,ref ExtendedLimits data,int size);
        [DllImport("kernel32.dll")]
        static extern bool AssignProcessToJobObject(SafeFileHandle job,IntPtr process);
        readonly SafeFileHandle handle;
        internal EngineLifetime(){
            handle=CreateJobObject(IntPtr.Zero,null);
            var data=new ExtendedLimits{Flags=0x2000}; // JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE
            if(!handle.IsInvalid&&!SetInformationJobObject(handle,9,ref data,Marshal.SizeOf(data)))handle.Dispose();
        }
        internal void Track(Process child){
            // Some managed Windows desktops prevent nested jobs. Normal shutdown
            // also stops the process by its original handle in BobEngine.Dispose.
            if(!handle.IsClosed&&!handle.IsInvalid)AssignProcessToJobObject(handle,child.Handle);
        }
        public void Dispose(){handle.Dispose();}
    }
}
