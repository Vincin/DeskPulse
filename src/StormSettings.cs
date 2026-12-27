using System;
using System.Drawing;
using System.Windows.Forms;

sealed partial class Flow
{
    void StormSettings()
    {
        using(var dialog=new Form { Text=Brand+Flow.T(" · 暴雨设置"," · Storm settings"),Icon=appIcon,ClientSize=new Size(390,642),
            AutoScaleMode=AutoScaleMode.Dpi,AutoScroll=true,BackColor=Color.White,
            Font=panel.Font,FormBorderStyle=FormBorderStyle.FixedDialog,
            MaximizeBox=false,MinimizeBox=false,StartPosition=FormStartPosition.CenterParent })
        {
            string[] titles={Flow.T("降雨强度","Rain intensity"),Flow.T("雨滴速度","Rain speed"),Flow.T("风力","Wind"),Flow.T("水花强度","Splashes"),Flow.T("云层厚度","Cloud thickness")};
            for(int i=0;i<titles.Length;i++) WeatherSlider(dialog,6+i,14+64*i,titles[i]);
            CheckBox enabled=new CheckBox { Left=22,Top=337,Width=310,Text=Flow.T("启用闪电（云内及落地）","Enable lightning"),
                Checked=storm.Settings[11]!=0 };
            dialog.Controls.Add(enabled);
            dialog.Controls.Add(new Label { Left=22,Top=377,Width=112,Text=Flow.T("闪电触发方式","Trigger") });
            ComboBox mode=new ComboBox { Left=138,Top=373,Width=217,
                DropDownStyle=ComboBoxStyle.DropDownList,AccessibleName=Flow.T("闪电触发方式","Trigger") };
            mode.Items.AddRange(new string[]{Flow.T("自然","Natural"),Flow.T("混合（自然和声音）","Natural + audio"),Flow.T("仅声音触发","Audio only")});
            mode.SelectedIndex=storm.Settings[Storm.Mode];
            dialog.Controls.Add(mode);
            TrackBar frequency=WeatherSlider(dialog,12,412,Flow.T("自然闪电频率","Natural lightning frequency"));
            TrackBar sensitivity=WeatherSlider(dialog,Storm.Sensitivity,476,Flow.T("声音触发灵敏度","Audio trigger sensitivity"));
            TrackBar brightness=WeatherSlider(dialog,13,540,Flow.T("闪电亮度","Lightning brightness"));
            Action sync=delegate {
                mode.Enabled=brightness.Enabled=enabled.Checked;
                frequency.Enabled=enabled.Checked && mode.SelectedIndex!=Storm.AudioOnly;
                sensitivity.Enabled=enabled.Checked && mode.SelectedIndex!=Storm.Natural;
            };
            sync();
            mode.SelectedIndexChanged+=delegate {
                storm.Settings[Storm.Mode]=mode.SelectedIndex;
                storm.Suspend();
                sync();
                Save();
            };
            enabled.CheckedChanged+=delegate {
                storm.Settings[11]=enabled.Checked?1:0;
                sync();
                storm.Suspend();
                Save();
            };
            dialog.Controls.Add(new Label { Left=22,Top=606,Width=358,Text=Flow.T("监听系统播放的声音。调整即时生效并自动保存。","Changes save automatically.") });
            dialog.ShowDialog(panel);
        }
    }

    TrackBar WeatherSlider(Form dialog,int index,int topY,string title)
    {
        Label label=new Label { Left=22,Top=topY,Width=330,Text=title+"    "+storm.Settings[index]+"%" };
        TrackBar bar=new TrackBar { Left=14,Top=topY+23,Width=350,AccessibleName=title,
            Minimum=storm.Minimum[index],Maximum=storm.Maximum[index],Value=storm.Settings[index],
            TickStyle=TickStyle.None,AutoSize=false,Height=36 };
        bar.ValueChanged+=delegate {
            storm.Settings[index]=bar.Value;
            label.Text=title+"    "+bar.Value+"%";
            Save();
        };
        dialog.Controls.AddRange(new Control[]{label,bar});
        return bar;
    }
}
