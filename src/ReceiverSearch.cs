using System;
using System.Collections.Generic;
using System.Threading;
using System.Windows.Forms;

partial class Program {
 partial class Settings {
    Dictionary<string,List<int>> found=new Dictionary<string,List<int>>();
    int searchGeneration,lastSenderPort;
    bool searching,autoPending,editedDuringSearch;
    bool SenderPort(out int value) {
       return int.TryParse(sendPort.Text.Trim(),System.Globalization.NumberStyles.None,
          System.Globalization.CultureInfo.InvariantCulture,out value) && value>0 && value<=65535;
    }
    void EnableSearch() {
       search.Enabled=false;
       if(searching || !sender.Checked || securityKey.Text.Trim().Length!=44) return;
       try {
          byte[] key=BridgeKey.Parse(securityKey.Text);
          Array.Clear(key,0,key.Length);
          search.Enabled=true;
       } catch(ArgumentException) {}
    }
    void ResetSearch() {
       searchGeneration++;
       autoPending=false;
       found.Clear();
       string host=destination.Text;
       destination.Items.Clear();
       destination.Text=host;
       ShowPorts(host,false);
       EnableSearch();
    }
    void ShowPorts(string host,bool choose) {
       string current=sendPort.Text;
       sendPort.Items.Clear();
       List<int> list;
       if(found.TryGetValue(host,out list)) {
          foreach(int p in list) sendPort.Items.Add(p.ToString());
          if(choose && !sendPort.Items.Contains(current)) current=list[0].ToString();
       }
       sendPort.Text=current;
    }
    void InitSearch() {
       lastSenderPort=int.Parse(sendPort.Text);
       securityKey.TextChanged+=delegate { ResetSearch(); };
       destination.TextChanged+=delegate {
          if(searching) editedDuringSearch=true;
          ShowPorts(destination.Text,false);
       };
       sendPort.TextChanged+=delegate { if(searching) editedDuringSearch=true; };
       destination.SelectionChangeCommitted+=delegate {
          // WinForms can commit an empty dropdown without selecting an item.
          string host=destination.SelectedItem as string;
          if(host!=null) ShowPorts(host,true);
       };
       Shown+=delegate { AutoSearch(); };
       search.Click+=delegate { FindReceivers(false); };
       EnableSearch();
    }
    void AutoSearch() {
       if(!Visible || !sender.Checked) return;
       // Re-entering Sender while the previous search finishes needs a fresh result.
       if(searching) { autoPending=true; return; }
       if(search.Enabled) FindReceivers(true);
    }
    void FindReceivers(bool automatic) {
       int target;
       if(!SenderPort(out target)) {
          if(automatic) return;
          MessageBox.Show(this,"Enter a port between 1 and 65535.","AudioBridge");
          return;
       }
       byte[] key=BridgeKey.Parse(securityKey.Text);
       searching=true;
       ResetSearch();
       editedDuringSearch=false;
       int generation=searchGeneration;
       search.Text="\uE712";
       ThreadPool.QueueUserWorkItem(delegate {
          Dictionary<string,List<int>> result;
          try {
#if SETTINGS_TEST
             result=MockSearch(key,target);
#elif TEST_PROFILE
             // Screenshots, tray and stress tests must never broadcast on the LAN.
             result=new Dictionary<string,List<int>>();
#else
             result=Discovery.Search(key,target);
#endif
          }
          catch(Exception) { result=null; }
          finally { Array.Clear(key,0,key.Length); }
          // The dialog may have closed while waiting for UDP replies.
          try { BeginInvoke((Action)delegate { FinishSearch(generation,automatic,result); }); }
          catch(InvalidOperationException) { /* Window handle already released. */ }
       });
    }
    void FinishSearch(int generation,bool automatic,Dictionary<string,List<int>> result) {
          if(IsDisposed || Disposing || !Visible) return;
          searching=false;
          search.Text="\uE721";
          EnableSearch();
          if(autoPending) { autoPending=false; AutoSearch(); return; }
          if(generation!=searchGeneration) return;
          // Never interrupt typing with a dropdown or a stale "not found" dialog.
          if(!automatic && editedDuringSearch) return;
          if(result!=null) found=result;
          if(found.Count==0) {
             if(automatic) return;
             MessageBox.Show(this,result!=null?
                "No receivers found. Check the Security Key, private network, port and firewall, or enter the destination manually.":
                "Receiver search failed. You can enter the destination manually.","AudioBridge",MessageBoxButtons.OK,MessageBoxIcon.Information);
             return;
          }
          foreach(string host in found.Keys) destination.Items.Add(host);
          ShowPorts(destination.Text,false);
          if(automatic) return;
          destination.Focus();
          destination.DroppedDown=true;
    }
 }
}
