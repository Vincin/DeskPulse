using Microsoft.Win32;
using System;
using System.Windows.Forms;

sealed partial class Flow
{
    const string RunKey=@"Software\Microsoft\Windows\CurrentVersion\Run";
    readonly ToolStripMenuItem startup=new ToolStripMenuItem();
    void ConfigureStartup()
    {
        menu.Items.Insert(6,startup);
        startup.Click+=delegate { SyncStartup(true); };
        menu.Opening+=delegate { SyncStartup(false); };
    }
    void SyncStartup(bool toggle)
    {
        string command="\""+Application.ExecutablePath+"\"";
        try
        {
            using(var key=toggle?Registry.CurrentUser.CreateSubKey(RunKey):Registry.CurrentUser.OpenSubKey(RunKey))
            {
                string entry=key==null?null:key.GetValue(Brand) as string;
                bool active=String.Equals(entry,command,StringComparison.OrdinalIgnoreCase);
                if(toggle)
                {
                    if(active) key.DeleteValue(Brand,false);
                    else key.SetValue(Brand,command,RegistryValueKind.String);
                    active=!active;
                }
                startup.Checked=active;
            }
        }
        catch(Exception e)
        {
            if(toggle) MessageBox.Show(T("无法更改启动项","Could not change startup settings")+"\n"+e.Message,Brand);
        }
    }
}
