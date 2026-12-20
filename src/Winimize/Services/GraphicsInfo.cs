using System.Runtime.InteropServices;

namespace Winimize;

internal record Adapter(string Name, ulong Dedicated, ulong Shared)
{
    public string Label => $"{Dedicated / 1073741824d:0.##} GB dedicados";
    public string Details => $"{Name} · {Label} · até {Shared / 1073741824d:0.##} GB compartilhados";
}
internal static class GraphicsInfo
{
    [DllImport("dxgi.dll", ExactSpelling = true)]
    static extern int CreateDXGIFactory1(in Guid iid, out IntPtr factory);
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct Description
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Name;
        public uint Vendor, Device, Subsystem, Revision;
        public nuint Dedicated, Reserved, Shared;
        public long Id;
        public uint Flags;
    }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int EnumAdapters1(IntPtr factory, uint index, out IntPtr adapter);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int GetDesc1(IntPtr adapter, out Description description);
    static T Method<T>(IntPtr obj, int index) where T : Delegate =>
        Marshal.GetDelegateForFunctionPointer<T>(Marshal.ReadIntPtr(Marshal.ReadIntPtr(obj), index * IntPtr.Size));
    public static Adapter[] Read()
    {
        List<Adapter> result = [];
        if (CreateDXGIFactory1(new Guid("770AAE78-F26F-4DBA-A829-253C83D1B387"), out var factory) < 0) return [];
        try
        {
            var next = Method<EnumAdapters1>(factory, 12);
            for (uint i = 0; next(factory, i, out var adapter) == 0; i++)
            {
                try
                {
                    if (Method<GetDesc1>(adapter, 10)(adapter, out var desc) == 0 && (desc.Flags & 2) == 0)
                        result.Add(new(desc.Name, desc.Dedicated, desc.Shared));
                }
                finally { Marshal.Release(adapter); }
            }
        }
        finally { Marshal.Release(factory); }
        return result.ToArray();
    }
}
