using System;

// Procedural stereo wood fire. Nothing in this generator reads loopback audio.
sealed class FireSynth
{
    public const int Rate=48000;
    readonly Random rng=new Random();
    readonly Pop[] voices=new Pop[16];
    int next,delay,gustTime;
    double gust=.6,goal=.6,low,mid,rumble,airL,airR,gain;
    public bool Silent { get { return gain==0; } }

    struct Pop
    {
        public double level,decay,attack,pan,filter,smooth,tail;
    }
    double Noise() { return rng.NextDouble()*2-1; }

    void Ignite()
    {
        // A larger split is often followed by several smaller embers.
        double kind=rng.NextDouble();
        bool split=kind<.085;
        bool tick=kind>.46;
        double duration=(split?.023:tick?.0018:.006)*(.45+rng.NextDouble());
        voices[next]=new Pop {
            level=(split?.64:tick?.115:.31)*(.38+.62*rng.NextDouble()),
            decay=Math.Exp(-1/(Rate*duration)),
            filter=(tick?.65:split?.15:.35)*(.72+.65*rng.NextDouble()),
            pan=Noise()*.56
        };
        next=(next+1)%voices.Length;
        double interval=(split || rng.NextDouble()<.28)
            ? .009+.046*rng.NextDouble()
            : .028-Math.Log(1-rng.NextDouble())*.12/(.35+gust);
        delay=(int)(Rate*interval);
    }

    static short Limit(double value)
    {
        return (short)(32760*value/Math.Sqrt(1+value*value));
    }

    public unsafe void Fill(short* output,int frames,int volume)
    {
        double target=volume*.01;
        for(int i=0;i<frames;i++)
        {
            if(--gustTime<=0) { goal=.22+.78*rng.NextDouble(); gustTime=rng.Next(5500,42000); }
            gust+=(goal-gust)*.00013;
            if(--delay<=0) Ignite();
            double white=Noise();
            low+=.037*(white-low);
            rumble+=.006*(low-rumble);
            mid+=.145*(white-mid);
            airL+=.36*(Noise()-airL);
            airR+=.36*(Noise()-airR);
            double bed=((low-rumble)*.68+(mid-low)*.118)*(.44+.62*gust);
            double left=bed+.033*airL, right=bed+.033*airR;
            for(int k=0;k<voices.Length;k++)
            {
                Pop p=voices[k];
                if(p.level<.00005) continue;
                double n=Noise();
                p.smooth+=p.filter*(n-p.smooth);
                p.tail+=.038*(p.smooth-p.tail);
                p.attack+=.18*(1-p.attack);
                double crack=(p.smooth-p.tail+.24*n)*p.level*p.attack;
                left+=crack*(1-p.pan);
                right+=crack*(1+p.pan);
                p.level*=p.decay;
                voices[k]=p;
            }
            // Slow fade-in, quicker release and click-free volume changes.
            gain+=(target-gain)*(gain<target?.00018:.00064);
            if(target==0 && gain<.00005) gain=0;
            *output++=Limit(left*gain);
            *output++=Limit(right*gain);
        }
    }
}
