using System;
using System.IO;
using System.Drawing;
using System.Diagnostics;
using System.Windows.Forms;

sealed partial class Flow
{
    readonly Timer frames=new Timer { Interval=30 };
    readonly Timer monitor=new Timer { Interval=1000 };
    readonly Stopwatch clock=new Stopwatch();
    static readonly string dataFolder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DeskPulse");
    readonly string path=Path.Combine(dataFolder,"settings.txt");
    string SettingsSource()
    {
        if(File.Exists(path)) return path;
        string previous=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"LumaBeat","settings.txt");
        if(File.Exists(previous)) return previous;
        var folder=new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
        string legacy=Path.Combine(folder.FullName,"settings.txt");
        if(File.Exists(legacy)) return legacy;
        if(folder.Name.Equals("dist",StringComparison.OrdinalIgnoreCase) && folder.Parent!=null)
        {
            string bin=Path.Combine(folder.Parent.FullName,"bin");
            if(File.Exists(Path.Combine(bin,"DeskLightFlow.exe")))
                return Path.Combine(bin,"settings.txt");
        }
        return path;
    }
    readonly int[] values={24,66,85,46,92,125};
    readonly int[] minimum={6,5,0}, maximum={65,100,250};
    int layout;
    enum Effect { Aurora, Fire, Storm }
    Effect effect=Effect.Fire;
    readonly int[] palettes=new int[2]; // Aurora, Fire
    int ActivePalette { get { return raining?0:palettes[(int)effect]; } }
    bool fire { get { return effect==Effect.Fire; } }
    bool raining { get { return effect==Effect.Storm; } }
    readonly Storm storm=new Storm();
    int[] ActiveValues { get { return raining ? storm.Settings : values; } }
    int Offset { get { return wallpaper?3:0; } }
    readonly int[] fireOpacity={50,69};
    int ActiveOpacity
    {
        get { return fire ? fireOpacity[wallpaper?1:0] : ActiveValues[Offset+1]; }
        set
        {
            if(fire) fireOpacity[wallpaper?1:0]=value;
            else ActiveValues[Offset+1]=value;
        }
    }
    ToolStripMenuItem top,wall,pause;
    Form panel;
    Audio audio;
    Audio.FireOutput fireplace;
    bool soundEnabled=true;
    int soundVolume=20;
    int flameJumpPercent=150;
    void SyncSound()
    {
        fireplace.SetVolume(fire && soundEnabled && !paused && surface!=null ? soundVolume : 0);
    }
    void LoadSettings()
    {
        try
        {
            string source=SettingsSource();
            if(!File.Exists(source)) return;
            string[] lines=File.ReadAllLines(source);
            if(lines.Length<7) return;
            int saved;
            if(lines.Length>=8 && int.TryParse(lines[7],out saved) && saved>=0 && saved<=2)
                layout=saved;
            if(lines.Length>=9)
                effect=lines[8]=="storm"?Effect.Storm:lines[8]=="aurora"?Effect.Aurora:Effect.Fire;
            wallpaper=lines[0]=="desktop";
            for(int i=0;i<6;i++)
            {
                int v;
                if(int.TryParse(lines[i+1],out v))
                    values[i]=Math.Min(maximum[i%3],Math.Max(minimum[i%3],v));
            }
            // Preserve the original nine lines. Derive missing fire values once
            // from the previous shared opacity, rounded to the nearest percent.
            for(int mode=0;mode<2;mode++)
            {
                int percent;
                if(lines.Length<=9+mode || !int.TryParse(lines[9+mode],out percent))
                    percent=(values[mode*3+1]*3+2)/4;
                fireOpacity[mode]=Math.Min(maximum[1],Math.Max(minimum[1],percent));
            }
            if(lines.Length>=12) soundEnabled=lines[11]=="on";
            if(lines.Length>=13 && int.TryParse(lines[12],out saved))
                soundVolume=Math.Max(0,Math.Min(100,saved));
            if(lines.Length>=14 && int.TryParse(lines[13],out saved))
                flameJumpPercent=Math.Max(0,Math.Min(300,saved));
            storm.Load(lines,14);
            int start=14+storm.Settings.Length;
            for(int i=0;i<palettes.Length && start+i<lines.Length;i++)
                if(int.TryParse(lines[start+i],out saved) && saved>=0 && saved<=4)
                    palettes[i]=saved;
            if(source!=path)
            {
                Directory.CreateDirectory(dataFolder);
                File.Copy(source,path,false);
            }
        }
        catch(IOException) {}
        catch(UnauthorizedAccessException) {}
    }
    void Save()
    {
        try
        {
            string nl=Environment.NewLine;
            Directory.CreateDirectory(dataFolder);
            File.WriteAllText(path,(wallpaper?"desktop":"overlay")+nl+string.Join(nl,values)
                +nl+layout+nl+effect.ToString().ToLowerInvariant()+nl+string.Join(nl,fireOpacity)
                +nl+(soundEnabled?"on":"off")+nl+soundVolume+nl+flameJumpPercent
                +nl+string.Join(nl,storm.Settings)+nl+string.Join(nl,palettes));
        }
        catch(Exception e) { tray.ShowBalloonTip(3000,Flow.T("无法保存设置","Cannot save settings"),e.Message,ToolTipIcon.Warning); }
    }
    void ChangeMode(bool desktop)
    {
        if(panel!=null) panel.Close();
        wallpaper=desktop;
        top.Checked=!desktop;
        wall.Checked=desktop;
        heightPercent=ActiveValues[Offset];
        RefreshHost();
        CheckHost();
        SyncSound();
    }
    void UpdateState()
    {
        CheckHost();
        SyncSound();
        tray.Text=Brand+" · "+(raining?Flow.T("暴雨","Storm"):fire?Flow.T("火焰","Fire"):Flow.T("极光","Aurora"))+" · "+(paused?Flow.T("已暂停","Paused"):surface==null?Flow.T("显示异常","Display error"):fire && fireplace.Unavailable?Flow.T("音效设备重连中","Reconnecting sound"):audio.Connected?Flow.T("系统音频已连接","Audio connected"):Flow.T("等待音频设备","Waiting for audio"));
    }
    void Frame()
    {
        if(surface==null || paused) return;
        if(!surface.Alive) { CloseSurface(); return; }
        int i=Offset;
        float gain=ActiveValues[i+2]*.01f;
        try
        {
            surface.Renderer.Render(surface.Bits,(float)clock.Elapsed.TotalSeconds,ActiveOpacity*.01f,
                audio.Bands,gain,layout,(int)effect,flameJumpPercent*.01f,ActivePalette,raining?storm:null,audio.TakeBurst());
            surface.Present();
        }
        catch(Exception e) { Failed(e); }
    }
    partial void StartFlow()
    {
        LoadSettings();
        LoadLanguage();
        if(Array.IndexOf(Environment.GetCommandLineArgs(),"--storm")>=0) effect=Effect.Storm;
        fireplace=new Audio.FireOutput();
        top=new ToolStripMenuItem(Flow.T("全局置顶","Always on top"),null,delegate { ChangeMode(false); Save(); });
        wall=new ToolStripMenuItem(Flow.T("壁纸模式","Wallpaper"),null,delegate { ChangeMode(true); Save(); });
        pause=new ToolStripMenuItem(Flow.T("暂停特效","Pause"),null,delegate {
            paused=!paused;
            if(paused) { storm.Suspend(); SyncSound(); }
            pause.Text=paused?Flow.T("继续显示","Resume"):Flow.T("暂停特效","Pause");
            RefreshHost();
            if(paused) { frames.Stop(); clock.Stop(); audio.Dispose(); audio=null; }
            else { audio=new Audio(); clock.Start(); frames.Start(); }
            UpdateState();
        });
        menu.Items.Insert(0,top);
        menu.Items.Insert(1,wall);
        menu.Items.Insert(2,new ToolStripSeparator());
        menu.Items.Insert(3,new ToolStripMenuItem(Flow.T("特效设置…","Settings…"),null,delegate { Settings(); }));
        menu.Items.Insert(4,pause);
        menu.Items.Insert(5,new ToolStripSeparator());
        AddLanguage();
        tray.DoubleClick+=delegate { Settings(); };
        audio=new Audio();
        ChangeMode(wallpaper);
        monitor.Tick+=delegate { UpdateState(); };
        frames.Tick+=delegate { Frame(); };
        clock.Start();
        monitor.Start();
        frames.Start();
        Frame();
    }
    partial void StopFlow()
    {
        frames.Dispose();
        monitor.Dispose();
        fireplace.Dispose();
        if(panel!=null) panel.Close();
        CloseSurface();
        if(audio!=null) audio.Dispose();
    }
    void Settings()
    {
        if(panel!=null) { panel.Activate(); return; }
        panel=new Form { Text=Brand+"  "+VersionLabel, Icon=appIcon, ClientSize=new Size(380,590), AutoScroll=true,
            Font=new Font("Microsoft YaHei UI",10), AutoScaleMode=AutoScaleMode.Dpi,
            FormBorderStyle=FormBorderStyle.FixedDialog, MaximizeBox=false,MinimizeBox=false,
            StartPosition=FormStartPosition.CenterScreen, BackColor=Color.White };
        panel.Controls.Add(new Label { Text=wallpaper?Flow.T("壁纸模式","Wallpaper"):Flow.T("全局置顶","Always on top"),
            Left=22,Top=18,Width=330,Height=32,ForeColor=Color.Teal });
        panel.Controls.Add(new Label { Left=22,Top=56,Width=90,Text=Flow.T("视觉特效","Effect") });
        ComboBox effects=new ComboBox { Left=115,Top=52,Width=98,DropDownStyle=ComboBoxStyle.DropDownList };
        Effect[] effectOrder={Effect.Fire,Effect.Storm,Effect.Aurora};
        foreach(Effect item in effectOrder)
            effects.Items.Add(item==Effect.Fire?Flow.T("火焰","Fire"):
                item==Effect.Storm?Flow.T("暴雨","Storm"):Flow.T("极光","Aurora"));
        effects.SelectedIndex=Array.IndexOf(effectOrder,effect);
        panel.Controls.Add(effects);
        ComboBox colors=new ComboBox { Left=221,Top=52,Width=130,DropDownStyle=ComboBoxStyle.DropDownList,
            AccessibleName=Flow.T("配色","Palette") };
        panel.Controls.Add(colors);
        colors.SelectionChangeCommitted+=delegate {
            if(raining || colors.SelectedIndex<0) return;
            palettes[(int)effect]=colors.SelectedIndex;
            Save();
            Frame();
        };
        TrackBar heightBar=Slider(0,Flow.T("最大高度","Maximum height"));
        TrackBar opacityBar=Slider(1,Flow.T("不透明度","Opacity"));
        TrackBar gainBar=Slider(2,Flow.T("音频灵敏度","Audio sensitivity"));
        Label jumpLabel=new Label { Left=22,Top=318,Width=340,Enabled=fire,
            Text=Flow.T("火焰跃动幅度    ","Flame response    ")+flameJumpPercent+"%" };
        TrackBar jump=new TrackBar { Left=14,Top=342,Width=350,Maximum=300,Value=flameJumpPercent,
            LargeChange=10,TickStyle=TickStyle.None,Enabled=fire,AccessibleName=Flow.T("火焰跃动幅度","Flame response") };
        jump.ValueChanged+=delegate {
            flameJumpPercent=jump.Value;
            jumpLabel.Text=Flow.T("火焰跃动幅度    ","Flame response    ")+flameJumpPercent+"%";
            Save();
        };
        panel.Controls.AddRange(new Control[] { jumpLabel,jump });
        CheckBox burn=new CheckBox { Left=22,Top=438,Width=195,Text=Flow.T("火焰燃烧音效","Fire crackle"),
            Checked=soundEnabled,Enabled=fire };
        Label volumeText=new Label { Left=218,Top=439,Width=134,TextAlign=ContentAlignment.MiddleRight,
            Text=Flow.T("音效音量  ","Volume  ")+soundVolume+"%",Enabled=fire && soundEnabled };
        TrackBar volume=new TrackBar { Left=14,Top=467,Width=350,Maximum=100,Value=soundVolume,
            TickStyle=TickStyle.None,Enabled=fire && soundEnabled,AccessibleName=Flow.T("音效音量","Volume") };
        panel.Controls.AddRange(new Control[] { burn,volumeText,volume });
        burn.CheckedChanged+=delegate {
            soundEnabled=burn.Checked;
            volume.Enabled=volumeText.Enabled=fire && soundEnabled;
            SyncSound();
            Save();
        };
        volume.ValueChanged+=delegate {
            soundVolume=volume.Value;
            volumeText.Text=Flow.T("音效音量  ","Volume  ")+soundVolume+"%";
            SyncSound();
            Save();
        };
        panel.Controls.Add(new Label { Left=22,Top=398,Width=90,Text=Flow.T("频谱排列","Spectrum") });
        ComboBox modes=new ComboBox { Left=115,Top=394,Width=236,DropDownStyle=ComboBoxStyle.DropDownList };
        modes.Items.AddRange(new object[] { Flow.T("经典 · 左低右高","Low to high"), Flow.T("对称 · 低频居中","Bass in center"), Flow.T("对称 · 低频两侧","Bass at edges") });
        modes.SelectedIndex=layout;
        modes.SelectedIndexChanged+=delegate { layout=modes.SelectedIndex; Save(); };
        panel.Controls.Add(modes);
        Label hint=new Label { Left=22,Top=516,Width=340,Height=70 };
        panel.Controls.Add(hint);
        Button weather=new Button { Left=22,Top=320,Width=328,Height=42,Text=Flow.T("暴雨设置  ·  云层、雨滴、水花与闪电","Storm settings…") };
        weather.Click+=delegate { StormSettings(); };
        panel.Controls.Add(weather);
        Action refresh=delegate {
            colors.Visible=!raining;
            effects.Width=raining?236:98;
            colors.Items.Clear();
            if(!raining)
            {
                colors.Items.Add(Flow.T("默认配色","Default"));
                colors.Items.AddRange(fire
                    ?new object[] { Flow.T("冰蓝","Ice Blue"),Flow.T("紫晶","Amethyst"),Flow.T("翡翠","Jade"),Flow.T("玫瑰金","Rose Gold") }
                    :new object[] { Flow.T("暮霞","Sunset"),Flow.T("深海","Deep Sea"),Flow.T("樱雪","Sakura"),Flow.T("琥珀","Amber") });
                colors.SelectedIndex=ActivePalette;
            }
            jump.Visible=jumpLabel.Visible=burn.Visible=volume.Visible=volumeText.Visible=!raining;
            weather.Visible=raining;
            jump.Enabled=jumpLabel.Enabled=burn.Enabled=fire;
            volume.Enabled=volumeText.Enabled=fire && soundEnabled;
            hint.Text=raining?Flow.T("暴雨为静音特效。系统播放的声音可影响雨势。可在暴雨设置中关闭闪电。","Storm reacts to playback without producing sound. Turn off lightning in Storm settings."):
                Flow.T("跃动幅度只调节声音带来的额外高度。100% 为原有幅度。设置自动保存。","Flame response adjusts extra height from audio. Changes save automatically.");
            heightBar.Value=ActiveValues[Offset];
            opacityBar.Value=ActiveOpacity;
            gainBar.Value=ActiveValues[Offset+2];
        };
        refresh();
        effects.SelectedIndexChanged+=delegate {
            if(effects.SelectedIndex<0) return;
            effect=effectOrder[effects.SelectedIndex];
            storm.Suspend();
            SyncSound();
            refresh();
            if(heightPercent!=ActiveValues[Offset])
            {
                heightPercent=ActiveValues[Offset];
                RefreshHost();
            }
            Save();
            UpdateState();
            Frame();
        };
        panel.FormClosed+=delegate { panel=null; };
        panel.Show();
    }
    TrackBar Slider(int index,string title)
    {
        int key=Offset+index,y=102+index*72;
        int initial=index==1 ? ActiveOpacity : ActiveValues[key];
        Label label=new Label { Left=22,Top=y,Width=340,Text=title+"    "+initial+"%" };
        TrackBar bar=new TrackBar { Minimum=minimum[index],Maximum=maximum[index],Value=initial,
            Left=14,Top=y+24,Width=350,TickStyle=TickStyle.None };
        bar.ValueChanged+=delegate {
            label.Text=title+"    "+bar.Value+"%";
            if(index==1)
            {
                if(ActiveOpacity==bar.Value) return;
                ActiveOpacity=bar.Value;
            }
            else
            {
                if(ActiveValues[key]==bar.Value) return;
                ActiveValues[key]=bar.Value;
            }
            if(index==0) { heightPercent=bar.Value; RefreshHost(); }
            Save();
        };
        bar.MouseUp+=delegate { CheckHost(); };
        panel.Controls.Add(label);
        panel.Controls.Add(bar);
        return bar;
    }
}
