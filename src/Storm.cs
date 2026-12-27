using System;

sealed class Storm
{
    // Overlay and desktop (height, opacity, sensitivity), followed by
    // rain, speed, wind, splash, cloud, lightning, frequency and light.
    public const int Mode=14, Sensitivity=15;
    public const int Natural=0, Mixed=1, AudioOnly=2;
    public readonly int[] Settings={12,84,85,12,94,105,76,100,38,72,76,1,42,65,Mixed,55};
    public readonly int[] Minimum={6,5,0,6,5,0,0,25,0,0,0,0,0,0,0,0};
    public readonly int[] Maximum={65,100,250,65,100,250,100,200,100,100,100,1,100,100,AudioOnly,100};
    public void Load(string[] lines,int start)
    {
        for(int i=0;i<Settings.Length && start+i<lines.Length;i++)
        {
            int v;
            if(int.TryParse(lines[start+i],out v))
                Settings[i]=Math.Max(Minimum[i],Math.Min(Maximum[i],v));
        }
    }
    double rainTime;
    float last=-1;
    readonly Random random=new Random();
    const float FirstFlashDelay=1.8f;
    public const int Capacity=8, FrameSize=8+Capacity*8;
    struct Strike
    {
        public float X,Y,End,Seed,Age;
        public bool Ground;
    }
    readonly Strike[] live=new Strike[Capacity];
    int count;
    float wait=FirstFlashDelay;
    bool nextGround;
    public void Suspend() { last=-1; count=0; wait=FirstFlashDelay; }
    bool Schedule(float dt,float burst)
    {
        bool natural=Settings[Mode]!=AudioOnly && Settings[12]>0;
        if(Settings[10]==0 || Settings[11]==0 || Settings[13]==0 || (!natural && Settings[Mode]==Natural))
        {
            wait=FirstFlashDelay; count=0;
            return false;
        }
        int kept=0;
        for(int i=0;i<count;i++)
        {
            Strike bolt=live[i];
            bolt.Age+=dt;
            if(bolt.Age<.95f) live[kept++]=bolt;
        }
        count=kept;
        if(natural) wait-=dt;
        else wait=FirstFlashDelay;
        bool hit=Settings[Mode]!=Natural && burst>=.88f-.008f*Settings[Sensitivity];
        if(!hit && (!natural || wait>0)) return false;
        if(natural)
        {
            float frequency=Settings[12]*.01f;
            double high=Math.Max(0,2*frequency-1);
            double jitter=random.NextDouble();
            wait=(float)(2+(2.1*(1-frequency)+2*jitter)/frequency-.8*high*(1+jitter));
        }
        nextGround=(hit && burst>=.82f) || random.NextDouble()<.80;
        return true;
    }
    public unsafe void Place(byte* row,float[] data,int start)
    {
        // Weighted reservoir sample of opaque cloud interiors in the BGRA row.
        int selected=-1;
        double total=0;
        for(int i=32;i<480;i++)
        {
            int density=Math.Min(row[i*4+2],Math.Min(row[i*4-2],row[i*4+6]));
            if(density<36) continue;
            double weight=density*density;
            total+=weight;
            if(random.NextDouble()*total<weight) selected=i;
        }
        if(selected<0) return;
        if(count==Capacity)
        {
            Array.Copy(live,1,live,0,Capacity-1);
            count--;
        }
        float x=(selected+.5f)/512;
        live[count++]=new Strike { X=x,Y=row[4*selected+1]/255f,
            End=x+.12f*((float)random.NextDouble()-.5f),
            Seed=(float)random.NextDouble()*700,Ground=nextGround };
        WriteStrikes(data,start);
    }
    void WriteStrikes(float[] data,int start)
    {
        data[start+5]=count;
        float brightness=Settings[13]*.01f;
        for(int i=0;i<count;i++)
        {
            Strike b=live[i];
            int offset=start+8+i*8;
            float age=b.Age;
            // Immediate attack so even a one-frame onset is visible.
            data[offset]=brightness*(float)Math.Exp(-(b.Ground?7.6:5.4)*age);
            data[offset+1]=b.X;
            data[offset+2]=b.Seed;
            data[offset+3]=b.Ground?1:0;
            data[offset+4]=b.End;
            data[offset+5]=b.Ground?brightness*(float)Math.Exp(-4.3*age):0;
            data[offset+6]=b.Y;
        }
    }
    public bool WriteFrame(float time,float[] data,int start,float burst)
    {
        float dt=last<0?0:Math.Min(.1f,Math.Max(0,time-last));
        last=time;
        rainTime+=dt*Settings[7]*.01;
        data[start]=(float)rainTime;
        data[start+1]=Settings[6]*.01f;
        data[start+2]=Settings[8]*.01f;
        data[start+3]=Settings[9]*.01f;
        data[start+4]=Settings[10]*.01f;
        bool locate=Schedule(dt,burst);
        WriteStrikes(data,start);
        return locate;
    }
}
