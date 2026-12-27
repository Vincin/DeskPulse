using System;
using System.IO;
using System.Text;
using System.Reflection;
using System.Runtime.InteropServices;
using P = System.IntPtr;

static class Com
{
    public static T Method<T>(P self,int slot) where T:class
    {
        P fn=Marshal.ReadIntPtr(Marshal.ReadIntPtr(self),slot*P.Size);
        return (T)(object)Marshal.GetDelegateForFunctionPointer(fn,typeof(T));
    }
    public static void Check(int hr) { if(hr<0) Marshal.ThrowExceptionForHR(hr); }
    public static void Drop(ref P obj) { if(obj!=P.Zero) Marshal.Release(obj); obj=P.Zero; }
}

sealed unsafe class Gpu : IDisposable
{
    [DllImport("d3d11.dll")]
    static extern int D3D11CreateDevice(P adapter,int driver,P software,int flags,P levels,int count,int sdk,out P device,out int level,out P context);
    [DllImport("d3dcompiler_47.dll")]
    static extern int D3DCompile(byte[] source,P length,string file,P defines,P include,string entry,string target,int flags,int flags2,out P code,out P errors);
    [DllImport("kernel32.dll",EntryPoint="RtlMoveMemory")]
    static extern void CopyBytes(P dest,P src,P size);
    delegate P Blob(P self);
    delegate int Create(P self,int[] desc,P data,out P obj);
    delegate int View(P self,P texture,P desc,out P view);
    delegate int Shader(P self,P bytes,P size,P linkage,out P obj);
    delegate void Bind(P self,P shader,P classes,int count);
    delegate void Target(P self,int count,ref P view,P depth);
    delegate void Buffers(P self,int first,int count,ref P buffer);
    delegate void Topology(P self,int mode);
    delegate void Viewport(P self,int n,float[] data);
    delegate void Update(P self,P resource,int index,P box,float[] data,int pitch,int depth);
    delegate void Draw(P self,int count,int start);
    delegate void Copy(P self,P dest,P src);
    [StructLayout(LayoutKind.Sequential)] struct Mapping { public P data; public int pitch,depth; }
    delegate int Map(P self,P texture,int index,int mode,int flags,out Mapping mapped);
    delegate void Unmap(P self,P texture,int index);

    P device,ctx,vs,ps,constants,color,readback,view;
    P rainShader,rainMap,rainTarget,rainInput,cloudReadback;
    readonly float[] rainViewport={0,0,512,3,0,1};
    readonly float[] screenViewport;
    readonly int width,height;
    readonly float[] values=new float[8+Spectrum.Count+Storm.FrameSize];
    P Compile(byte[] source,string name,string profile,int slot)
    {
        P code,errors,result;
        int hr=D3DCompile(source,(P)source.Length,"aurora.hlsl",P.Zero,P.Zero,name,profile,0,0,out code,out errors);
        try
        {
            if(hr<0 && errors!=P.Zero) throw new Exception(Marshal.PtrToStringAnsi(Com.Method<Blob>(errors,3)(errors)));
            Com.Check(hr);
            Com.Check(Com.Method<Shader>(device,slot)(device,Com.Method<Blob>(code,3)(code),Com.Method<Blob>(code,4)(code),P.Zero,out result));
            return result;
        }
        finally { Com.Drop(ref errors); Com.Drop(ref code); }
    }
    public Gpu(int w,int h)
    {
        width=w; height=h;
        screenViewport=new float[]{0,0,w,h,0,1};
        try
        {
            int level;
            Com.Check(D3D11CreateDevice(P.Zero,1,P.Zero,32,P.Zero,0,7,out device,out level,out ctx));
            byte[] source;
            using(var reader=new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("aurora")))
                source=Encoding.UTF8.GetBytes(reader.ReadToEnd());
            vs=Compile(source,"Vertex","vs_4_0",12);
            ps=Compile(source,"Pixel","ps_4_0",15);
            rainShader=Compile(source,"RainSource","ps_4_0",15);
            Com.Check(Com.Method<Create>(device,3)(device,new int[]{values.Length*4,0,4,0,0,0},P.Zero,out constants));
            // BGRA8 default render target plus a CPU-readable staging copy.
            Create texture=Com.Method<Create>(device,5);
            Com.Check(texture(device,new int[]{w,h,1,1,87,1,0,0,32,0,0},P.Zero,out color));
            Com.Check(texture(device,new int[]{w,h,1,1,87,1,0,3,0,0x20000,0},P.Zero,out readback));
            Com.Check(Com.Method<View>(device,9)(device,color,P.Zero,out view));
            // Three wind slopes and one cloud row used only on strike frames.
            Com.Check(texture(device,new int[]{512,4,1,1,87,1,0,0,32|8,0,0},P.Zero,out rainMap));
            Com.Check(texture(device,new int[]{512,4,1,1,87,1,0,3,0,0x20000,0},P.Zero,out cloudReadback));
            Com.Check(Com.Method<View>(device,9)(device,rainMap,P.Zero,out rainTarget));
            Com.Check(Com.Method<View>(device,7)(device,rainMap,P.Zero,out rainInput));
            Com.Method<Target>(ctx,33)(ctx,1,ref view,P.Zero);
            Com.Method<Viewport>(ctx,44)(ctx,1,screenViewport);
            Com.Method<Topology>(ctx,24)(ctx,4);
            Com.Method<Bind>(ctx,11)(ctx,vs,P.Zero,0);
            Com.Method<Bind>(ctx,9)(ctx,ps,P.Zero,0);
            Com.Method<Buffers>(ctx,16)(ctx,0,1,ref constants);
        }
        catch { Dispose(); throw; }
    }
    void PrepareRain(Storm storm,bool locate)
    {
        rainViewport[3]=locate?4:3;
        Com.Method<Target>(ctx,33)(ctx,1,ref rainTarget,P.Zero);
        Com.Method<Viewport>(ctx,44)(ctx,1,rainViewport);
        Com.Method<Bind>(ctx,9)(ctx,rainShader,P.Zero,0);
        Com.Method<Draw>(ctx,13)(ctx,3,0);
        Com.Method<Target>(ctx,33)(ctx,1,ref view,P.Zero);
        Com.Method<Viewport>(ctx,44)(ctx,1,screenViewport);
        Com.Method<Bind>(ctx,9)(ctx,ps,P.Zero,0);
        if(locate)
        {
            Com.Method<Copy>(ctx,47)(ctx,cloudReadback,rainMap);
            Mapping clouds;
            Com.Check(Com.Method<Map>(ctx,14)(ctx,cloudReadback,0,1,0,out clouds));
            try { storm.Place((byte*)clouds.data+3*clouds.pitch,values,8+Spectrum.Count); }
            finally { Com.Method<Unmap>(ctx,15)(ctx,cloudReadback,0); }
            Com.Method<Update>(ctx,48)(ctx,constants,0,P.Zero,values,0,0);
        }
        Com.Method<Buffers>(ctx,8)(ctx,0,1,ref rainInput);
    }
    public void Render(P dest,float time,float opacity,float[] bands,float gain,int layout,int effect,float flameJump,int palette,Storm storm,float burst)
    {
        values[0]=width; values[1]=height; values[2]=time; values[3]=opacity;
        values[4]=gain; values[5]=layout; values[6]=effect;
        values[7]=flameJump;
        lock(bands) Array.Copy(bands,0,values,8,Spectrum.Count);
        bool locate=storm!=null && storm.WriteFrame(time,values,8+Spectrum.Count,burst);
        values[8+Spectrum.Count+6]=palette; // Former padding beside strikeCount
        Com.Method<Update>(ctx,48)(ctx,constants,0,P.Zero,values,0,0);
        if(storm!=null) PrepareRain(storm,locate);
        Com.Method<Draw>(ctx,13)(ctx,3,0);
        if(storm!=null)
        {
            P empty=P.Zero;
            Com.Method<Buffers>(ctx,8)(ctx,0,1,ref empty);
        }
        Com.Method<Copy>(ctx,47)(ctx,readback,color);
        Mapping m;
        Com.Check(Com.Method<Map>(ctx,14)(ctx,readback,0,1,0,out m));
        try
        {
            int stride=width*4;
            if(stride==m.pitch) CopyBytes(dest,m.data,(P)(stride*height));
            else for(int y=0;y<height;y++) CopyBytes(dest+y*stride,m.data+y*m.pitch,(P)stride);
        }
        finally { Com.Method<Unmap>(ctx,15)(ctx,readback,0); }
    }
    public void Dispose()
    {
        Com.Drop(ref ctx); Com.Drop(ref view); Com.Drop(ref color); Com.Drop(ref readback);
        Com.Drop(ref rainInput); Com.Drop(ref rainTarget); Com.Drop(ref rainMap); Com.Drop(ref rainShader);
        Com.Drop(ref cloudReadback);
        Com.Drop(ref constants); Com.Drop(ref ps); Com.Drop(ref vs); Com.Drop(ref device);
    }
}
