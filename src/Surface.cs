using System;
using System.Drawing;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.ComponentModel;

sealed class Surface : NativeWindow, IDisposable
{
    const string User = "user32.dll", Gdi = "gdi32.dll";
    [DllImport(User)] static extern IntPtr FindWindow(string cls,string name);
    [DllImport(User)] static extern IntPtr FindWindowEx(IntPtr parent,IntPtr after,string cls,string name);
    [DllImport(User)] static extern IntPtr SendMessageTimeout(IntPtr h,int msg,IntPtr w,IntPtr l,int flags,int timeout,out IntPtr result);
    [DllImport(User)] static extern int GetWindowLong(IntPtr h,int index);
    [DllImport(User)] static extern bool ScreenToClient(IntPtr h,ref Point p);
    [DllImport(User)] static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,int flags);
    [DllImport(User)] static extern bool ShowWindow(IntPtr h,int cmd);
    [DllImport(User)] static extern bool IsWindowVisible(IntPtr h);
    [DllImport(User,SetLastError=true)] static extern bool UpdateLayeredWindow(IntPtr h,IntPtr dest,IntPtr pos,ref Size size,IntPtr dc,ref Point origin,int key,ref uint blend,int flags);
    [DllImport(Gdi)] static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport(Gdi)] static extern IntPtr CreateDIBSection(IntPtr dc,int[] info,int usage,out IntPtr bits,IntPtr section,int offset);
    [DllImport(Gdi)] static extern IntPtr SelectObject(IntPtr dc,IntPtr obj);
    [DllImport(Gdi)] static extern bool DeleteObject(IntPtr obj);
    [DllImport(Gdi)] static extern bool DeleteDC(IntPtr dc);

    static IntPtr Desktop(out IntPtr after)
    {
        after = IntPtr.Zero;
        IntPtr zero = IntPtr.Zero, prog = FindWindow("Progman",null), result;
        if (prog == zero) return zero;
        SendMessageTimeout(prog,0x052C,(IntPtr)13,(IntPtr)1,2,800,out result);
        // Raised desktop on newer Explorer builds, insert beneath the icon view.
        IntPtr icons = FindWindowEx(prog,zero,"SHELLDLL_DefView",null);
        if (icons != zero && (GetWindowLong(prog,-20) & 0x200000) != 0)
        {
            after = icons;
            return prog;
        }
        IntPtr top = zero;
        while ((top = FindWindowEx(zero,top,null,null)) != zero)
        {
            if (FindWindowEx(top,zero,"SHELLDLL_DefView",null) == zero) continue;
            IntPtr worker = FindWindowEx(zero,top,"WorkerW",null);
            if (worker != zero && IsWindowVisible(worker)) return worker;
        }
        return zero;
    }

    IntPtr dc, bitmap, previous;
    public readonly IntPtr Bits;
    public readonly Gpu Renderer;
    public readonly Rectangle Area;
    Size size;
    bool shown;
    public bool Alive { get { return Handle != IntPtr.Zero && (!shown || IsWindowVisible(Handle)); } }

    public Surface(Rectangle area,int height,bool wallpaper)
    {
        Area = area;
        size = new Size(area.Width,height);
        Point p = new Point(area.Left,area.Bottom-height);
        IntPtr parent = IntPtr.Zero, after = (IntPtr)(-1);
        if (wallpaper)
        {
            parent = Desktop(out after);
            if (parent == IntPtr.Zero || !ScreenToClient(parent,ref p))
                throw new Exception(Flow.T("桌面图层不可用，请切换到全局置顶。","Wallpaper unavailable. Try Always on top."));
        }
        try
        {
            // Layered + transparent bypasses hit testing even across processes.
            CreateHandle(new CreateParams { Caption=Flow.Brand, Parent=parent,
                Style=wallpaper ? 0x40000000 : unchecked((int)0x80000000),
                ExStyle=0x080800A0, Width=size.Width, Height=size.Height });
            if (!SetWindowPos(Handle,after,p.X,p.Y,size.Width,size.Height,0x10))
                throw new Exception(Flow.T("无法定位特效窗口","Cannot position the effect window"));
            dc = CreateCompatibleDC(IntPtr.Zero);
            int[] info = {40,size.Width,-height,0x00200001,0,0,0,0,0,0,0};
            bitmap = CreateDIBSection(dc,info,0,out Bits,IntPtr.Zero,0);
            if (dc == IntPtr.Zero || bitmap == IntPtr.Zero) throw new OutOfMemoryException();
            previous = SelectObject(dc,bitmap);
            Renderer = new Gpu(size.Width,size.Height);
        }
        catch { Dispose(); throw; }
    }

    public void Present()
    {
        Point origin = Point.Empty;
        uint blend = 0x01FF0000;
        if (!UpdateLayeredWindow(Handle,IntPtr.Zero,IntPtr.Zero,ref size,dc,ref origin,0,ref blend,2))
            throw new Win32Exception();
        if (!shown) { ShowWindow(Handle,4); shown=true; }
    }
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x84) { m.Result=(IntPtr)(-1); return; }
        if (m.Msg == 0x21) { m.Result=(IntPtr)3; return; }
        base.WndProc(ref m);
    }
    public void Dispose()
    {
        if (Renderer != null) Renderer.Dispose();
        if (Handle != IntPtr.Zero) DestroyHandle();
        if (dc != IntPtr.Zero)
        {
            SelectObject(dc,previous);
            DeleteDC(dc);
            dc=IntPtr.Zero;
        }
        if (bitmap != IntPtr.Zero) { DeleteObject(bitmap); bitmap=IntPtr.Zero; }
    }
}
