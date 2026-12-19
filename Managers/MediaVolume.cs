using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace iiMenu.Managers
{
    internal static class MediaVolume
    {
        [DllImport("ole32.dll")] static extern int CoCreateInstance(ref Guid cls, IntPtr outer, int context, ref Guid iid, out IntPtr obj);
        [DllImport("kernel32.dll", CharSet=CharSet.Unicode, ExactSpelling=true)]
        static extern int GetApplicationUserModelId(IntPtr process, ref uint length, StringBuilder id);
        delegate int Endpoint(IntPtr self,int flow,int role,out IntPtr endpoint);
        delegate int Activate(IntPtr self,ref Guid iid,int context,IntPtr args,out IntPtr obj);
        delegate int Get(IntPtr self,out IntPtr obj);
        delegate int Number(IntPtr self,out int value);
        delegate int Item(IntPtr self,int index,out IntPtr obj);
        delegate int Read(IntPtr self,out float value);
        delegate int Write(IntPtr self,float value,IntPtr context);
        static T Method<T>(IntPtr obj,int index) where T:Delegate =>
            Marshal.GetDelegateForFunctionPointer<T>(Marshal.ReadIntPtr(Marshal.ReadIntPtr(obj),index*IntPtr.Size));
        static void Release(IntPtr obj) { if(obj!=IntPtr.Zero) Marshal.Release(obj); }
        static bool Matches(int pid,string app)
        {
            try
            {
                using var process=Process.GetProcessById(pid);
                var id=new StringBuilder(512);
                uint size=512;
                if(GetApplicationUserModelId(process.Handle,ref size,id)==0 && string.Equals(id.ToString(),app,StringComparison.OrdinalIgnoreCase)) return true;
                string name=process.ProcessName;
                return string.Equals(name,app,StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(name+".exe",app,StringComparison.OrdinalIgnoreCase);
            }
            catch { return false; }
        }
        internal static float Access(string app,float? requested)
        {
            if(string.IsNullOrEmpty(app)) return -1;
            IntPtr devices=IntPtr.Zero, output=IntPtr.Zero, manager=IntPtr.Zero, list=IntPtr.Zero;
            try
            {
                var cls=new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E");
                var iid=new Guid("A95664D2-9614-4F35-A746-DE8DB63617E6");
                var sessions=new Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F");
                var control=new Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D");
                var volume=new Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8");
                if(CoCreateInstance(ref cls,IntPtr.Zero,1,ref iid,out devices)!=0 ||
                   Method<Endpoint>(devices,4)(devices,0,1,out output)!=0 ||
                   Method<Activate>(output,3)(output,ref sessions,1,IntPtr.Zero,out manager)!=0 ||
                   Method<Get>(manager,5)(manager,out list)!=0 ||
                   Method<Number>(list,3)(list,out int count)!=0) return -1;
                for(int i=0;i<count;i++)
                {
                    IntPtr entry=IntPtr.Zero, extended=IntPtr.Zero, scalar=IntPtr.Zero;
                    try
                    {
                        if(Method<Item>(list,4)(list,i,out entry)!=0 ||
                            Method<Number>(entry,3)(entry,out int state)!=0 || state==2 ||
                            Marshal.QueryInterface(entry,ref control,out extended)!=0 ||
                            Method<Number>(extended,14)(extended,out int pid)!=0 || pid<=0 || !Matches(pid,app) ||
                            Marshal.QueryInterface(entry,ref volume,out scalar)!=0) continue;
                        if(requested.HasValue && Method<Write>(scalar,3)(scalar,requested.Value,IntPtr.Zero)!=0) return -1;
                        if(Method<Read>(scalar,4)(scalar,out float actual)==0) return actual;
                    }
                    finally { Release(scalar);Release(extended);Release(entry); }
                }
            }
            catch (Exception) { return -1; }
            finally { Release(list);Release(manager);Release(output);Release(devices); }
            return -1;
        }
    }
}
