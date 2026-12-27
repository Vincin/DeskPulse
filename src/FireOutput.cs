using System;
using System.Threading;
using System.Runtime.InteropServices;
using P=System.IntPtr;

sealed unsafe partial class Audio
{
    // Separate WASAPI shared stream with its own lifetime and volume.
    public sealed class FireOutput : IDisposable
    {
        delegate int Frames(P client,out int frames);
        delegate int Acquire(P render,int count,out P data);
        delegate int Commit(P render,int count,int flags);
        [StructLayout(LayoutKind.Sequential,Pack=2)]
        struct WaveFormat
        {
            public short tag,channels;
            public int rate,bytes;
            public short align,bits,extra;
        }

        readonly AutoResetEvent wake=new AutoResetEvent(false);
        readonly Thread thread;
        volatile bool closing;
        volatile int volume;
        public volatile bool Unavailable;
        public FireOutput()
        {
            thread=new Thread(Run){IsBackground=true};
            thread.SetApartmentState(ApartmentState.MTA);
            thread.Start();
        }
        public void SetVolume(int value)
        {
            if(volume==value) return;
            volume=value;
            wake.Set();
        }
        public void Dispose()
        {
            closing=true;
            wake.Set();
            if(thread.Join(1200)) wake.Dispose();
        }
        void Run()
        {
            while(!closing)
            {
                if(volume==0) { Unavailable=false; wake.WaitOne(); continue; }
                try { Play(); }
                catch(Exception)
                {
                    Unavailable=true;
                    if(!closing) wake.WaitOne(1500);
                }
            }
        }
        void Play()
        {
            Guid cls=new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E");
            Guid iid=new Guid("A95664D2-9614-4F35-A746-DE8DB63617E6");
            Guid clientId=new Guid("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2");
            Guid renderId=new Guid("F294ACFC-3146-4483-A7BF-ADDCA7C260E2");
            P en=P.Zero,dev=P.Zero,client=P.Zero,render=P.Zero;
            bool started=false;
            try
            {
                Com.Check(CoCreateInstance(ref cls,P.Zero,1,ref iid,out en));
                string current=DefaultDevice(en,out dev);
                Com.Check(Com.Method<Activate>(dev,3)(dev,ref clientId,23,P.Zero,out client));
                WaveFormat format=new WaveFormat { tag=1,channels=2,rate=FireSynth.Rate,
                    bytes=FireSynth.Rate*4,align=4,bits=16 };
                // Let the shared audio engine convert PCM to the device mix format.
                Com.Check(Com.Method<Initialize>(client,3)(client,0,unchecked((int)0x88000000),
                    800000,0,(P)(&format),P.Zero));
                Com.Check(Com.Method<Service>(client,14)(client,ref renderId,out render));
                int capacity;
                Com.Check(Com.Method<Frames>(client,4)(client,out capacity));
                Frames padding=Com.Method<Frames>(client,6);
                Acquire acquire=Com.Method<Acquire>(render,3);
                Commit commit=Com.Method<Commit>(render,4);
                FireSynth synth=new FireSynth();
                int check=0;
                bool switching=false;
                while(true)
                {
                    if(++check>=120 && !closing && !switching)
                    {
                        check=0;
                        P next=P.Zero;
                        try { switching=DefaultDevice(en,out next)!=current; }
                        finally { Com.Drop(ref next); }
                    }
                    int target=closing || switching ? 0 : volume;
                    int queued;
                    Com.Check(padding(client,out queued));
                    if(target==0 && synth.Silent)
                    {
                        if(queued==0) break;
                    }
                    else if(queued<capacity)
                    {
                        int count=capacity-queued;
                        P data;
                        Com.Check(acquire(render,count,out data));
                        synth.Fill((short*)data,count,target);
                        Com.Check(commit(render,count,0));
                        if(!started)
                        {
                            Com.Check(Com.Method<Simple>(client,10)(client));
                            started=true;
                            Unavailable=false;
                        }
                    }
                    wake.WaitOne(9);
                }
            }
            finally
            {
                if(started) Com.Method<Simple>(client,11)(client);
                Com.Drop(ref render); Com.Drop(ref client); Com.Drop(ref dev); Com.Drop(ref en);
            }
        }
    }
}
