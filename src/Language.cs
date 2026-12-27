using System;
using System.IO;
using System.Globalization;
using System.Windows.Forms;

sealed partial class Flow
{
    static bool english=CultureInfo.CurrentUICulture.TwoLetterISOLanguageName!="zh";
    internal static string T(string zh,string en) { return english?en:zh; }
    string LanguageFile { get { return Path.Combine(dataFolder,"language.txt"); } }
    void LoadLanguage()
    {
        try {
            if(File.Exists(LanguageFile)) english=File.ReadAllText(LanguageFile)=="en";
        } catch(IOException) {} catch(UnauthorizedAccessException) {}
    }
    ToolStripMenuItem language=new ToolStripMenuItem("语言 / Language");
    void AddLanguage()
    {
        language.DropDownItems.Add("简体中文",null,delegate { SwitchLanguage(false); });
        language.DropDownItems.Add("English",null,delegate { SwitchLanguage(true); });
        menu.Items.Insert(5,language);
        ConfigureStartup();
        menu.Items.Insert(7,updates);
        updates.Click+=CheckUpdates;
        LocalizeMenu();
    }
    void LocalizeMenu()
    {
        top.Text=T("全局置顶","Always on top");
        wall.Text=T("壁纸模式","Wallpaper");
        startup.Text=T("开机启动","Start with Windows");
        updates.Text=T("检查更新…","Check for updates…");
        pause.Text=paused?T("继续显示","Resume"):T("暂停特效","Pause");
        menu.Items[3].Text=T("特效设置…","Settings…");
        menu.Items[menu.Items.Count-1].Text=T("退出","Exit");
        for(int i=0;i<2;i++) ((ToolStripMenuItem)language.DropDownItems[i]).Checked=english==(i==1);
    }
    void SwitchLanguage(bool en)
    {
        if(english==en) return;
        english=en;
        LocalizeMenu();
        UpdateState();
        if(panel!=null) { panel.Close(); Settings(); }
        try {
            Directory.CreateDirectory(dataFolder);
            File.WriteAllText(LanguageFile,en?"en":"zh");
        } catch(Exception ex) { tray.ShowBalloonTip(3000,T("无法保存语言","Cannot save language"),ex.Message,ToolTipIcon.Warning); }
    }
}
