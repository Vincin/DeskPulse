using System;
using System.Threading;
using System.Windows.Forms;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Reflection;

[assembly: AssemblyTitle(Flow.Brand)]
[assembly: AssemblyProduct(Flow.Brand)]
[assembly: AssemblyDescription("Audio-reactive desktop effects")]
[assembly: AssemblyVersion("0.1.0.0")]
[assembly: AssemblyFileVersion("0.1.0.0")]
[assembly: AssemblyInformationalVersion(Flow.VersionLabel)]

sealed partial class Flow : ApplicationContext
{
    internal const string Brand="DeskPulse";
    internal const string VersionLabel="0.01";
    readonly Icon appIcon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    [STAThread] static void Main()
    {
        bool first;
        using (var guard = new Mutex(true, "Local\\DeskLightFlow.Primary", out first))
        {
            if (!first)
            {
                if(Array.IndexOf(Environment.GetCommandLineArgs(),"--updated")<0) return;
                try { if(!guard.WaitOne(15000)) return; }
                catch(AbandonedMutexException) {}
            }
            System.Net.ServicePointManager.SecurityProtocol|=System.Net.SecurityProtocolType.Tls12;
            SetProcessDPIAware();
            Application.EnableVisualStyles();
            using (var app = new Flow())
                Application.Run(app);
            guard.ReleaseMutex();
        }
    }

    readonly ContextMenuStrip menu = new ContextMenuStrip();
    readonly NotifyIcon tray = new NotifyIcon();
    partial void StartFlow();
    partial void StopFlow();

    Flow()
    {
        tray.Icon = appIcon;
        tray.Text = Brand+Flow.T(" · 特效"," · Effects");
        tray.ContextMenuStrip = menu;
        menu.Items.Add(Flow.T("退出","Exit"), null, delegate { ExitThread(); });
        tray.Visible = true;
        StartFlow();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && tray.Visible)
        {
            tray.Visible = false;
            StopFlow();
            tray.Dispose();
            menu.Dispose();
            if(appIcon!=null) appIcon.Dispose();
        }
        base.Dispose(disposing);
    }
}
