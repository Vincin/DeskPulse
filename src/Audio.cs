using System;
using System.Threading;
using System.Runtime.InteropServices;
using P=System.IntPtr;

sealed unsafe partial class Audio : IDisposable
{
    [DllImport("ole32.dll")] static extern int CoCreateInstance(ref Guid cls,P outer,int context,ref Guid iid,out P obj);
    delegate int Endpoint(P s,int flow,int role,out P device);
    delegate int Get(P s,out P value);
    delegate int Activate(P s,ref Guid id,int scope,P args,out P client);
    delegate int Initialize(P s,int mode,int flags,long duration,long period,P format,P session);
    delegate int Service(P s,ref Guid id,out P capture);
    delegate int Simple(P s);
    delegate int Packet(P s,out P samples,out int frames,out int flags,P deviceTime,P clock);
    delegate int ReleasePacket(P s,int frames);

    public readonly float[] Bands=new float[Spectrum.Count];
    public volatile bool Connected;
    readonly object burstLock=new object();
    float pendingBurst;
    int burstTime;
    public float TakeBurst()
    {
        lock(burstLock)
        {
            float value=unchecked((uint)(Environment.TickCount-burstTime))<120 ? pendingBurst : 0;
            pendingBurst=0;
            return value;
        }
    }

    // Compare 10 ms windows with the recent playback level, before FFT smoothing.
    sealed class BurstDetector
    {
        readonly int window;
        int frames;
        double squares,peak,background,previous,trough,crest;
        bool rising;
        float onset;
        public BurstDetector(int rate) { window=Math.Max(1,rate/100); }
        public void Push(double sample,Audio owner)
        {
            squares+=sample*sample;
            peak=Math.Max(peak,Math.Abs(sample));
            if(++frames<window) return;
            double level=.75*Math.Sqrt(squares/frames)+.25*peak;
            frames=0; squares=peak=0;
            // Use a local valley as well as the longer background. A second
            // beat can start while the previous one is still decaying.
            if(rising && level<crest*.91)
            {
                rising=false;
                trough=level;
            }
            if(!rising) trough=Math.Min(level,trough*.80+previous*.20);
            double rise=(level-trough)/(trough+.012);
            double edge=(level-previous)/(previous+.012);
            double contrast=(level-trough)/(background+.012);
            // Give an attack crossing a window boundary one window to peak.
            if(onset>0)
            {
                owner.PublishBurst(Math.Max(onset,(float)Math.Min(1,.60*rise+.22*contrast)));
                onset=0;
            }
            if(!rising && level>.007 && rise>.11 && edge>.055 && contrast>.075)
            {
                onset=(float)Math.Min(1,.60*Math.Min(rise,edge*2.5)+.22*contrast);
                rising=true;
                crest=level;
            }
            if(rising) crest=Math.Max(crest,level);
            background+=(level-background)*(level>background?.08:.045);
            previous=level;
        }
        public void Silence(Audio owner)
        {
            if(onset>0) owner.PublishBurst(onset);
            onset=0;
            frames=0; squares=peak=previous=0;
            background*=.84;
            rising=false; trough=crest=0;
        }
    }
    void PublishBurst(float strength)
    {
        lock(burstLock)
        {
            int now=Environment.TickCount;
            if(unchecked((uint)(now-burstTime))>=120 || strength>=pendingBurst)
            {
                pendingBurst=strength;
                burstTime=now;
            }
        }
    }
    readonly ManualResetEvent stop=new ManualResetEvent(false);
    readonly Thread worker;
    public Audio()
    {
        worker=new Thread(Run){IsBackground=true};
        worker.SetApartmentState(ApartmentState.MTA);
        worker.Start();
    }
    public void Dispose()
    {
        stop.Set();
        if (worker.Join(1000)) stop.Dispose();
    }
    void Run()
    {
        do
        {
            try { Capture(); }
            catch (Exception) { /* Audio endpoint may disappear or be held exclusively. */ }
            Connected=false;
            lock(burstLock) pendingBurst=0;
            lock(Bands) Array.Clear(Bands,0,Bands.Length);
        } while(!stop.WaitOne(1300));
    }
    static string DefaultDevice(P enumerator,out P device)
    {
        Com.Check(Com.Method<Endpoint>(enumerator,4)(enumerator,0,0,out device));
        P id;
        Com.Check(Com.Method<Get>(device,5)(device,out id));
        try { return Marshal.PtrToStringUni(id); }
        finally { Marshal.FreeCoTaskMem(id); }
    }
    void Capture()
    {
        Guid cls=new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E");
        Guid iid=new Guid("A95664D2-9614-4F35-A746-DE8DB63617E6");
        Guid clientId=new Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2");
        Guid captureId=new Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317");
        P en=P.Zero,dev=P.Zero,client=P.Zero,fmt=P.Zero,cap=P.Zero;
        try
        {
            Com.Check(CoCreateInstance(ref cls,P.Zero,1,ref iid,out en));
            string current=DefaultDevice(en,out dev);
            Com.Check(Com.Method<Activate>(dev,3)(dev,ref clientId,23,P.Zero,out client));
            Com.Check(Com.Method<Get>(client,8)(client,out fmt));
            int type=Marshal.ReadInt16(fmt), channels=Marshal.ReadInt16(fmt,2);
            int rate=Marshal.ReadInt32(fmt,4), bits=Marshal.ReadInt16(fmt,14);
            if(type==-2) type=Marshal.ReadInt32(fmt,24);
            if(!((type==3 && bits==32)||(type==1 && (bits==16 || bits==32 || bits==24)))) return;
            Com.Check(Com.Method<Initialize>(client,3)(client,0,0x20000,1500000,0,fmt,P.Zero));
            Com.Check(Com.Method<Service>(client,14)(client,ref captureId,out cap));
            Com.Check(Com.Method<Simple>(client,10)(client));
            Packet read=Com.Method<Packet>(cap,3);
            ReleasePacket release=Com.Method<ReleasePacket>(cap,4);
            Connected=true;
            int ticks=0, emptyReads=0;
            Spectrum spectrum=new Spectrum(rate);
            BurstDetector detector=new BurstDetector(rate);
            while(!stop.WaitOne(15))
            {
                if(++ticks%100==0)
                {
                    P next=P.Zero;
                    try { if(DefaultDevice(en,out next)!=current) break; }
                    finally { Com.Drop(ref next); }
                }
                bool active=false;
                for(int k=0;k<32;k++)
                {
                    int count,flags;
                    P ptr;
                    int hr=read(cap,out ptr,out count,out flags,P.Zero,P.Zero);
                    Com.Check(hr);
                    if(hr==0x08890001 || count==0) break;
                    try
                    {
                        if((flags&2)!=0) continue;
                        active=true;
                        byte* data=(byte*)ptr;
                        for(int i=0;i<count;i++)
                        {
                            double sample=0;
                            for(int j=0;j<channels;j++,data+=bits/8)
                            {
                                if(type==3) sample+=*(float*)data;
                                else if(bits==16) sample+=*(short*)data/32768.0;
                                else if(bits==32) sample+=*(int*)data/2147483648.0;
                                else sample+=((data[0]<<8)|(data[1]<<16)|(data[2]<<24))/2147483648.0;
                            }
                            spectrum.Push(sample/channels);
                            detector.Push(sample/channels,this);
                        }
                    }
                    finally { Com.Check(release(cap,count)); }
                }
                if(active) emptyReads=0;
                if(active || ++emptyReads>=2) spectrum.Analyze(active,Bands);
                if(!active && emptyReads>=2) detector.Silence(this);
            }
        }
        finally
        {
            Marshal.FreeCoTaskMem(fmt);
            Com.Drop(ref cap); Com.Drop(ref client); Com.Drop(ref dev); Com.Drop(ref en);
        }
    }
}
