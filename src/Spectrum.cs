using System;

// One per endpoint. The analysis window spans roughly 90 ms at 44.1 / 48 kHz.
sealed class Spectrum
{
    public const int Count=128;
    readonly int n;
    readonly double[] ring,window,re,im,cos,sin;
    readonly int[] reverse;
    readonly double[] center=new double[Count+2], power=new double[Count];
    readonly float[] levels=new float[Count];
    int cursor;

    public Spectrum(int rate)
    {
        n=1024;
        while(n<16384 && n<rate*.064) n*=2;
        ring=new double[n]; window=new double[n]; re=new double[n]; im=new double[n];
        cos=new double[n]; sin=new double[n]; reverse=new int[n];
        for(int i=0;i<n;i++)
        {
            double angle=2*Math.PI*i/n;
            cos[i]=Math.Cos(angle); sin[i]=-Math.Sin(angle);
            window[i]=.5-.5*cos[i];
            reverse[i]=(reverse[i>>1]>>1)|((i&1)*(n>>1));
        }
        double ratio=Math.Pow(Math.Min(20000,rate*.48)/24.0,1.0/(Count-1));
        for(int i=0;i<center.Length;i++) center[i]=24.0*n/rate*Math.Pow(ratio,i-1);
    }
    public void Push(double sample)
    {
        ring[cursor]=sample;
        cursor=(cursor+1)&(n-1);
    }
    void Transform()
    {
        for(int i=0;i<n;i++)
        {
            re[reverse[i]]=ring[(cursor+i)&(n-1)]*window[i];
            im[i]=0;
        }
        for(int span=2;span<=n;span*=2)
        {
            int half=span/2,step=n/span;
            for(int start=0;start<n;start+=span)
            for(int j=0;j<half;j++)
            {
                int a=start+j,b=a+half,k=j*step;
                double x=cos[k]*re[b]-sin[k]*im[b];
                double y=sin[k]*re[b]+cos[k]*im[b];
                re[b]=re[a]-x; im[b]=im[a]-y;
                re[a]+=x; im[a]+=y;
            }
        }
    }
    public void Analyze(bool active,float[] output)
    {
        if(active) Transform();
        else Array.Clear(ring,0,n);
        for(int i=0;i<Count;i++)
        {
            double c=center[i+1], radius=Math.Max(1,c-center[i]);
            double sum=0;
            if(active)
            for(int k=Math.Max(1,(int)(c-radius));k<=c+radius && k<n/2;k++)
            {
                double weight=Math.Max(0,1-Math.Abs(k-c)/radius);
                sum+=weight*(re[k]*re[k]+im[k]*im[k]);
            }
            double x=(double)i/(Count-1);
            double magnitude=Math.Sqrt(sum)*4/n;
            double signal=Math.Max(0,magnitude-.00018)*(13+30*x*x);
            double target=signal/(.55+signal);
            levels[i]+=(float)((target-levels[i])*(target>levels[i]?.43+.22*x:.075+.095*x));
            power[i]=levels[i];
        }
        // Broader spatial shoulders for bass. Preserve narrow peaks on the treble end.
        lock(output)
        for(int i=0;i<Count;i++)
        {
            double width=3.6-2.5*i/(Count-1.0),sum=0,weight=0;
            for(int j=Math.Max(0,i-9);j<=Math.Min(Count-1,i+9);j++)
            {
                double d=(j-i)/width,w=Math.Exp(-.5*d*d);
                sum+=w*power[j]; weight+=w;
            }
            output[i]=(float)(.32*power[i]+.68*sum/weight);
        }
    }
}
