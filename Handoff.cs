enum ActionKind { None, Take, Release }
class Handoff {
    public bool Owned;
    bool blocked;
    long? started, quiet;

    public void Yield() {
        Owned=false;
        blocked=true;
        started=quiet=null;
    }

    public ActionKind Sample(long ms,bool playing,bool connected) {
        if(Owned && !connected) Yield();
        if(playing) {
            quiet=null;
            started??=ms;
            if(!blocked && !connected && ms-started>=1000) {
                blocked=true;
                return ActionKind.Take;
            }
        } else {
            started=null;
            quiet??=ms;
            if(ms-quiet>=3000) blocked=false;
            if(Owned && ms-quiet>=20000) {
                // The idle interval already passed. Allow the next video immediately.
                Owned=false;
                return ActionKind.Release;
            }
        }
        return ActionKind.None;
    }

    public static void Test() {
        var h=new Handoff();
        void Check(long t,bool playing,bool connected,ActionKind expected=ActionKind.None) {
            if(h.Sample(t,playing,connected)!=expected) throw new Exception($"Failed at {t}");
        }
        Check(0,true,false); Check(1000,true,false,ActionKind.Take);
        Check(3000,true,false); h.Owned=true;
        Check(4000,false,true); Check(23000,true,true); Check(25000,false,true);
        Check(45000,false,true,ActionKind.Release);
        Check(46000,true,false); Check(47000,true,false,ActionKind.Take);
        h.Yield(); Check(49000,true,false);
        Check(50000,false,false); Check(53000,false,false);
        Check(54000,true,false); Check(55000,true,false,ActionKind.Take);
        h.Owned=true; Check(56000,true,false); Check(60000,true,false);
        Check(61000,false,true); Check(85000,false,true);
    }
}
