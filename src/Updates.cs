using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Security.Cryptography;
using System.Web.Script.Serialization;
using System.Windows.Forms;

sealed partial class Flow
{
    readonly ToolStripMenuItem updates=new ToolStripMenuItem();
    const string Repo="Vincin/DeskPulse";
    public sealed class Release
    {
        public string tag_name { get; set; }
        public string body { get; set; }
        public bool prerelease { get; set; }
        public bool draft { get; set; }
    }
    sealed class Client : WebClient
    {
        protected override WebRequest GetWebRequest(Uri address)
        {
            WebRequest req=base.GetWebRequest(address);
            req.Timeout=30000;
            return req;
        }
    }
    async void CheckUpdates(object sender,EventArgs args)
    {
        if(!updates.Enabled) return;
        updates.Enabled=false;
        string temporary=null;
        try
        {
            using(var client=new Client())
            {
                client.Headers["User-Agent"]=Brand+"/"+VersionLabel;
                client.Encoding=Encoding.UTF8;
                string json=await client.DownloadStringTaskAsync(new Uri("https://api.github.com/repos/"+Repo+"/releases/latest"));
                Release release=new JavaScriptSerializer().Deserialize<Release>(json);
                if(release==null || release.draft || release.prerelease ||
                   !Regex.IsMatch(release.tag_name??"",@"\Av[0-9]{1,5}\.[0-9]{2}\z"))
                    throw new InvalidDataException(T("版本信息无效","Invalid release metadata"));
                string tag=release.tag_name;
                if(new Version(tag.Substring(1))<=new Version(VersionLabel))
                {
                    MessageBox.Show(T("当前已是最新版本。","DeskPulse is up to date."),Brand+" "+VersionLabel);
                    return;
                }
                string notes=release.body??"";
                Match checksum=Regex.Match(notes,@"(?m)^SHA-256: ([0-9A-Fa-f]{64})\r?$");
                if(!checksum.Success) throw new InvalidDataException(T("缺少校验值","Missing checksum"));
                string summary=notes.Remove(checksum.Index,checksum.Length).Trim();
                if(summary.Length>700) summary=summary.Substring(0,700)+"…";
                if(MessageBox.Show(Brand+" "+VersionLabel+" → "+tag+"\n\n"+summary+"\n\n"+
                    T("下载并重启更新？","Download and restart now?"),Brand,MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes) return;
                string target=Application.ExecutablePath;
                temporary=target+"."+Guid.NewGuid().ToString("N")+".download";
                var url=new Uri("https://github.com/"+Repo+"/releases/download/"+tag+"/DeskPulse.exe");
                await client.DownloadFileTaskAsync(url,temporary);
                using(var sha=SHA256.Create())
                using(var input=File.OpenRead(temporary))
                {
                    string actual=BitConverter.ToString(sha.ComputeHash(input)).Replace("-","");
                    if(!actual.Equals(checksum.Groups[1].Value,StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException(T("文件校验失败","Checksum mismatch"));
                }
                string backup=target+"."+Guid.NewGuid().ToString("N")+".backup";
                File.Move(target,backup);
                try
                {
                    File.Move(temporary,target);
                    temporary=null;
                    Process.Start(new ProcessStartInfo(target,"--updated"){UseShellExecute=false});
                }
                catch
                {
                    if(temporary==null) File.Replace(backup,target,null);
                    else File.Move(backup,target);
                    throw;
                }
                ExitThread();
            }
        }
        catch(Exception e)
        {
            MessageBox.Show(T("更新失败，请稍后重试。","Update failed. Try again later.")+"\n"+e.Message,Brand);
        }
        finally
        {
            if(temporary!=null) try { File.Delete(temporary); } catch(IOException) {} catch(UnauthorizedAccessException) {}
            updates.Enabled=true;
        }
    }
}
