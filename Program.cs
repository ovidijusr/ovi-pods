using System.Diagnostics;
using System.Runtime.InteropServices;
using Windows.Media.Control;
using Manager=Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager;
using Status=Windows.Media.Control.GlobalSystemMediaTransportControlsSessionPlaybackStatus;

class Tray : NativeWindow {
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr hwnd,int id,uint mods,uint key);
    readonly NotifyIcon icon=new(){Icon=SystemIcons.Application,Text="OviPods"};
    readonly ToolStripMenuItem state=new("Starting…"){Enabled=false};
    readonly ToolStripMenuItem auto=new("Switch on media playback"){CheckOnClick=true};
    readonly ToolStripMenuItem toggle=new("Connect");
    readonly System.Windows.Forms.Timer timer=new(){Interval=500};
    readonly Handoff handoff=new();
    static readonly string dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"OviPods");
    static readonly string off=Path.Combine(dir,"manual");
    Manager manager;
    bool busy,wasPlaying;
    long nextScan;
    string previous,last;
    static void Log(string message) {
        try {
            var path=Path.Combine(dir,"events.log");
            if(new FileInfo(path) is {Exists:true,Length:>262144}) File.Move(path,path+".old",true);
            File.AppendAllText(path,$"{DateTime.Now:s} {message}\n");
        } catch(IOException) {}
    }
    void Show(string msg) {
        if(last==msg) return;
        last=state.Text=msg;
        icon.Text="OviPods · "+msg[..Math.Min(msg.Length,50)];
        Log(msg);
    }
    public Tray() {
        CreateHandle(new CreateParams());
        var menu=icon.ContextMenuStrip=new ContextMenuStrip();
        menu.Items.Add(state);
        menu.Items.Add(toggle);
        if(RegisterHotKey(Handle,1,0x4009,0x41)) toggle.ShortcutKeyDisplayString="Win+Alt+A";
        else Log("Shortcut unavailable");
        auto.Checked=!File.Exists(off);
        auto.CheckedChanged+=(_,_)=>{
            if(auto.Checked) File.Delete(off);
            else {File.WriteAllText(off,""); handoff.Yield();}
        };
        menu.Items.Add(auto);
        menu.Items.Add("Bluetooth settings",null,(_,_)=>Settings());
        menu.Items.Add("Exit",null,(_,_)=>Application.Exit());
        toggle.Click+=(_,_)=>Tick(true);
        icon.MouseClick+=(_,e)=>{if(e.Button==MouseButtons.Left) Tick(true);};
        icon.Visible=true;
        timer.Tick+=(_,_)=>Tick(false);
        timer.Start();
        Application.ApplicationExit+=(_,_)=>{timer.Stop(); icon.Dispose(); DestroyHandle();};
    }
    static void Settings()=>Process.Start(new ProcessStartInfo("ms-settings:bluetooth"){UseShellExecute=true});
    protected override void WndProc(ref Message m) {
        if(m.Msg==0x312) Tick(true);
        base.WndProc(ref m);
    }
    async void Tick(bool manual) {
        if(busy) return;
        busy=true;
        try {
            bool playing=false;
            if(auto.Checked && !manual) {
                manager??=await Manager.RequestAsync();
                playing=manager.GetSessions().Any(s=>s.GetPlaybackInfo()?.PlaybackStatus==Status.Playing);
            }
            if(!manual && Environment.TickCount64<nextScan && playing==wasPlaying) return;
            wasPlaying=playing;
            var snap=Audio.Read();
            nextScan=Environment.TickCount64+(snap.Group.Length==0?5000:500);
            var connected=snap.Output!=null;
            toggle.Text=connected?"Release AirPods":"Take AirPods";
            if(snap.Group.Length==0) {
                toggle.Text="Pair AirPods";
                Show(playing?"Media playing · pair AirPods":"Waiting for paired AirPods");
                if(manual) Settings();
                return;
            }
            var action=manual ? (connected?ActionKind.Release:ActionKind.Take)
                : auto.Checked ? handoff.Sample(Environment.TickCount64,playing,connected) : ActionKind.None;
            if(action==ActionKind.None) {
                Show(connected ? handoff.Owned && !playing ? "Paused · releasing after 20s" : "Connected"
                    : playing ? "Media playing · disconnected" : "Ready");
                return;
            }
            if(manual) handoff.Yield();
            bool take=action==ActionKind.Take;
            Show(take?"Connecting…":"Releasing…");
            if(take) previous=snap.Default;
            var after=await Audio.Switch(snap,take);
            if(take) {
                handoff.Owned=!manual;
                if(after.Default!=after.Output.Id) Audio.Route(after.Output.Id);
                if(Audio.Read().Default!=after.Output.Id) throw new Exception("Select AirPods in Sound settings.");
            } else {
                if(snap.Default==snap.Output?.Id && previous!=null && previous!=after.Default)
                    Audio.Route(previous);
                previous=null;
            }
            Show(take?"Connected":"Released");
        } catch(Exception ex) {
            Show(ex.Message);
            if(manual) icon.ShowBalloonTip(3500,"OviPods",ex.Message,ToolTipIcon.Warning);
        } finally {busy=false;}
    }
    [STAThread] static int Main(string[] args) {
        Directory.CreateDirectory(dir);
        if(args.Contains("--test")) {
            try {
                Handoff.Test();
                Log($"PASS handoff tests. AirPods endpoints: {Audio.Read().Group.Length}");
                return 0;
            } catch(Exception ex) {Log(ex.ToString()); return 1;}
        }
        using var mutex=new Mutex(true,@"Local\OviPods",out bool first);
        if(!first) return 0;
        ApplicationConfiguration.Initialize();
        var tray=new Tray();
        Application.Run();
        GC.KeepAlive(tray);
        return 0;
    }
}
