using System;
using System.Windows.Forms;
using System.Drawing;
using System.IO;

sealed partial class Flow
{
    Surface surface;
    bool wallpaper, paused;
    int heightPercent=22;
    DateTime retry;
    void CloseSurface()
    {
        if (surface != null) surface.Dispose();
        surface=null;
    }
    void RefreshHost()
    {
        CloseSurface();
        retry=DateTime.MinValue;
    }
    void Failed(Exception e)
    {
        CloseSurface();
        retry=DateTime.UtcNow.AddSeconds(10);
        tray.ShowBalloonTip(4000,Flow.T("特效已隐藏","Effects hidden"),e.Message,ToolTipIcon.Warning);
        try
        {
            Directory.CreateDirectory(dataFolder);
            File.WriteAllText(Path.Combine(dataFolder,"error.log"),e.ToString());
        }
        catch (IOException) {}
        catch (UnauthorizedAccessException) {}
    }
    void CheckHost()
    {
        if (paused || DateTime.UtcNow < retry) return;
        Rectangle area=Screen.PrimaryScreen.WorkingArea;
        if (surface != null && surface.Alive && area == surface.Area) return;
        CloseSurface();
        try { surface=new Surface(area,Math.Max(1,area.Height*heightPercent/100),wallpaper); }
        catch (Exception e) { Failed(e); }
    }
}
