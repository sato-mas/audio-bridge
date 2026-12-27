using System;
using System.Security.Cryptography;
using System.Windows.Forms;

static class BridgeKey {
 public static byte[] RandomBytes(int n){
    byte[] b=new byte[n];
    using(var rng=RandomNumberGenerator.Create()) rng.GetBytes(b);
    return b;
 }
 public static string Generate(){return Convert.ToBase64String(RandomBytes(32));}
 public static byte[] Parse(string value){
    string text=(value??"").Trim();
    if(text.Length==44){
       try {
          var bytes=Convert.FromBase64String(text);
          if(bytes.Length==32 && Convert.ToBase64String(bytes)==text) return bytes;
       } catch(FormatException){}
    }
    throw new ArgumentException("Enter a 44-character Base64 security key or generate a new one.");
 }
 public static string Protect(string value){
    byte[] bytes=Parse(value);
    try{return Convert.ToBase64String(ProtectedData.Protect(bytes,null,DataProtectionScope.CurrentUser));}
    finally{Array.Clear(bytes,0,bytes.Length);}
 }
 public static byte[] Read(string encoded){
    if(!string.IsNullOrEmpty(encoded)){
       try{
          var key=ProtectedData.Unprotect(Convert.FromBase64String(encoded),null,DataProtectionScope.CurrentUser);
          if(key.Length==32) return key;
       }catch(FormatException){} catch(CryptographicException){}
    }
    return null;
 }
 public const string Missing="Security key missing or unreadable. Use 'AudioBridge.exe key generate' or 'AudioBridge.exe key set'.";
 static string Input(){
    if(Console.IsInputRedirected) return Console.ReadLine();
    Console.Write("Enter security key: ");
    var value=new System.Text.StringBuilder();
    for(;;){
       var k=Console.ReadKey(true);
       if(k.Key==ConsoleKey.Escape) throw new OperationCanceledException("Cancelled.");
       if(k.Key==ConsoleKey.Enter){Console.WriteLine();return value.ToString();}
       if(k.Key==ConsoleKey.Backspace && value.Length>0){value.Length--;Console.Write("\b \b");}
       else if(!char.IsControl(k.KeyChar)){value.Append(k.KeyChar);Console.Write('*');}
    }
 }
 public static int Command(string[] args){
    if(args.Length!=2) throw new ArgumentException("Usage: AudioBridge.exe key generate|set|copy|status");
    Config c=Config.Load()??new Config();
    byte[] current=Read(c.ProtectedKey);
    switch(args[1]){
       case "status":
          Console.WriteLine("Security key: "+(current!=null?"Configured":string.IsNullOrEmpty(c.ProtectedKey)?"Not configured":"Unreadable"));
          Console.WriteLine("Encryption: AES-256-GCM");
          return 0;
       case "copy":
          if(current==null) throw new InvalidOperationException(Missing);
          Clipboard.SetText(Convert.ToBase64String(current));
          Console.WriteLine("Security key copied to clipboard.");
          return 0;
       case "generate": case "set":
          if(!string.IsNullOrEmpty(c.ProtectedKey)){
             Console.Write("Replace the existing security key? Type YES to continue: ");
             if(Console.ReadLine()!="YES") return 2;
          }
          c.ProtectedKey=Protect(args[1]=="generate"?Generate():Input());
          c.SaveKeyOnly();
          Console.WriteLine("Security key saved. Restart any running streams to use it.");
          return 0;
       default: throw new ArgumentException("Usage: AudioBridge.exe key generate|set|copy|status");
    }
 }
}
