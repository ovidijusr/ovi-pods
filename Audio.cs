using NAudio.CoreAudioApi;
using BtAudio = AirPodsConnect.BtAudio;
using System.Runtime.InteropServices;

record Endpoint(string Id,string Name,bool Active,bool Render);
record Snapshot(Endpoint[] Group,string Default) {
    public Endpoint Output => Group.FirstOrDefault(e=>e.Render && e.Active);
}
static class Audio {
    public static Snapshot Read() {
        using var api = new MMDeviceEnumerator();
        string current = null;
        try {
            using var device = api.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
            current = device.ID;
        } catch(COMException) {}
        var list = new List<Endpoint>();
        foreach(var d in api.EnumerateAudioEndPoints(DataFlow.All,DeviceState.All)) {
            using(d) {
                string name;
                try { name = d.FriendlyName; }
                catch(COMException) { name = ""; }
                if(!name.Contains("AirPods",StringComparison.OrdinalIgnoreCase)) {
                    var path = $@"SOFTWARE\Microsoft\Windows\CurrentVersion\MMDevices\Audio\{d.DataFlow}\{d.ID.Split('.').Last()}\Properties";
                    using var props = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(path);
                    const string key = "{b3f8fa53-0004-438e-9003-51a46e139bfc},";
                    name += " " + props?.GetValue(key+"6")+" "+props?.GetValue(key+"26");
                }
                if(name.Contains("AirPods",StringComparison.OrdinalIgnoreCase))
                    list.Add(new(d.ID,name,d.State==DeviceState.Active,d.DataFlow==DataFlow.Render));
            }
        }
        // Never send requests to multiple pairs. Prefer Max over other AirPods.
        var max = list.Where(e=>e.Name.Contains("Max",StringComparison.OrdinalIgnoreCase)).ToList();
        if(max.Count>0) list=max;
        var sorted=list.OrderByDescending(e=>e.Render).ThenBy(e=>e.Name.Contains("Hands-Free")).ToArray();
        if(sorted.Count(e=>e.Render && !e.Name.Contains("Hands-Free"))>1)
            throw new InvalidOperationException("Multiple pairs found. Rename one without AirPods.");
        return new(sorted,current);
    }

    public static async Task<Snapshot> Switch(Snapshot before,bool take) {
        foreach(var e in before.Group) {
            try {
                int hr=BtAudio.Send(e.Id,take ? BtAudio.Reconnect : BtAudio.Disconnect);
                if(hr<0) continue;
                for(int i=0;i<16;i++) {
                    await Task.Delay(250);
                    var now=Read();
                    if(take ? now.Output!=null : !now.Group.Any(x=>x.Active)) return now;
                }
            } catch(COMException) {}
        }
        throw new InvalidOperationException(take ? "Could not connect. Check range and pairing." : "Windows still reports a connection.");
    }

    // Windows' undocumented PolicyConfig interface. Leave communications alone.
    [ComImport,Guid("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9")]
    class Policy {}
    [ComImport,Guid("F8679F50-850A-41CF-9C72-430F290290C8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPolicy {
        void GetMixFormat(); void GetDeviceFormat(); void ResetDeviceFormat();
        void SetDeviceFormat(); void GetProcessingPeriod(); void SetProcessingPeriod();
        void GetShareMode(); void SetShareMode(); void GetPropertyValue(); void SetPropertyValue();
        void SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string id,Role role);
    }
    public static void Route(string id) {
        if(id==null || BtAudio.GetState(id)!=1) return;
        var policy=(IPolicy)new Policy();
        policy.SetDefaultEndpoint(id,Role.Multimedia);
        policy.SetDefaultEndpoint(id,Role.Console);
    }
}
