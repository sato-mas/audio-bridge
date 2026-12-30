using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows.Forms;

partial class Program {
 static bool RestartTest {
    get { return File.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"restart.test")); }
 }
 static void TestRestartStartup(EventWaitHandle show) {
    if(!RestartTest) return;
    int count=receivers==null?1:receivers.Length;
    using(var p=Process.GetCurrentProcess()) LogTray("Restart PID "+p.Id);
    LogTray("Restart ready "+count);
    // Only open the initial dialog. Apply must reopen it without our help.
    if(count==3) show.Set();
 }
 static void TestRestartDialog(Settings dialog) {
    if(!RestartTest) return;
    dialog.Shown+=delegate {
       dialog.BeginInvoke((Action)delegate {
          if(receivers==null) { LogTray("Unexpected settings after OK"); return; }
          int count=receivers.Length;
          string action=count==3?"Apply":"OK";
          Button remove=null,commit=null;
          foreach(Control c in dialog.Controls) {
             if(c.AccessibleName=="Remove port "+count) remove=(Button)c;
             if(c.Text==action) commit=(Button)c;
          }
          remove.PerformClick();
          LogTray("Restart dialog "+action+" "+count);
          commit.PerformClick();
       });
    };
 }
}
