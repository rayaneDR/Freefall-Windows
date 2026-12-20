using System;
using System.IO;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
partial class Launcher{
 Window badge; TextBlock badgeText;
 void Badge(bool show){
   if(!show){if(badge!=null)badge.Close();badge=null;badgeText=null;return;}
   badgeText=new TextBlock{Text="●  Freefall   ·   Starting    F8 to stop",Foreground=System.Windows.Media.Brushes.White,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,FontSize=13,FontWeight=FontWeights.SemiBold};
   badge=new Window{Width=254,Height=36,Top=SystemParameters.WorkArea.Top+10,Left=SystemParameters.WorkArea.Right-265,Topmost=true,ShowInTaskbar=false,ShowActivated=false,WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,AllowsTransparency=true,Background=System.Windows.Media.Brushes.Transparent,Content=new Border{Background=Paint("#EE22232A"),CornerRadius=new CornerRadius(18),Child=badgeText}};
   badge.SourceInitialized+=(s,e)=>{var h=new System.Windows.Interop.WindowInteropHelper(badge).Handle;SetWindowLong(h,-20,GetWindowLong(h,-20)|0x08000020);};
   badge.Show();
 }
 bool hands;Process capture;int epoch;DateTime until;string pinned;int pid;
 string Phrase(string raw){
  string t=Regex.Replace(raw.Trim().ToLowerInvariant(),@"[\u064b-\u065fـ]","").TrimEnd('.','!','?','،','؟',' ');
  t=Regex.Replace(t,@"^(freefall|free fall|فري فال|فريفال|please|عافاك|s'il te plaît)[,، ]+","");
  if(Regex.IsMatch(t,@"^(stop( listening| voice)?|cancel voice|arrête|stoppe|حبس|وقف|سالي|توقف|صافي|باراكا)$"))return null;
  if(Regex.IsMatch(t,@"^(حل|حل ليا|افتح|إفتح|فتح|ouvre|lance) (الحاسبة|الآلة الحاسبة|الحاسبه|الكالكيلاتريس|الكالكولاتور|la calculatrice|calculatrice)$"))return "open calculator";
  if(Regex.IsMatch(t,@"^(حل|حل ليا|افتح|إفتح|فتح|ouvre|lance) (المفكرة|النوت باد|نوت باد|المذكرات|le bloc.notes|bloc.notes)$"))return "open notepad";
  if(Regex.IsMatch(t,@"^(scroll down( on the page)?|go down|descends?|défile vers le bas|هبط|نزل|انزل|أنزل|هبط لتحت|نزل لتحت|سكرول لتحت|لتحت)$"))return "scroll down";
  if(Regex.IsMatch(t,@"^(scroll up( on the page)?|go up|monte|remonte|défile vers le haut|طلع|اطلع|طلع لفوق|سكرول لفوق|لفوق)$"))return "scroll up";
  if(Regex.IsMatch(t,@"^(نسخ|كوبي|انسخ|copie|copy)$"))return "press control+c";
  if(Regex.IsMatch(t,@"^(لصق|كولي|الصق|colle|paste)$"))return "press control+v";
  if(Regex.IsMatch(t,@"^(حدد الكل|اختار كلشي|sélectionne tout|select all)$"))return "press control+a";
  if(Regex.IsMatch(t,@"^(رجع|تراجع|annule|undo)$"))return "undo";
  if(Regex.IsMatch(t,@"^(اضغط هنا|كليكي|كليك|انقر هنا|clique|clique ici)$"))return "click";
  if(Regex.IsMatch(t,@"^(زيد فالحجم|كبر|agrandis)$"))return "zoom in";
  if(Regex.IsMatch(t,@"^(صغر|réduis)$"))return "zoom out";
  var m=Regex.Match(raw.Trim(),@"^(?:كتب ليا|كتب|اكتب|أكتب|écris|tape)\s+(.+)$",RegexOptions.IgnoreCase);
  return m.Success&&Vendor==1?"type "+m.Groups[1].Value:raw;
 }
 bool Pinned(){
    if(pinned=="Entire display")return simple&&target.Text==pinned&&mode.SelectedIndex!=2;
    try{using(var p=Process.GetProcessById(pid))return p.ProcessName.Equals(pinned,StringComparison.OrdinalIgnoreCase)&&p.MainWindowHandle!=IntPtr.Zero&&target.Text==pinned;}catch{return false;}
 }
 void VoiceStart(){
   if(hands){VoiceOff();return;}
   if(process!=null||recording||busySpeech||Demo)return;
   pinned=target.Text.Trim();if(pinned.Length==0||!target.Items.Contains(pinned)){MessageBox.Show(window,"Pick an open app in Share first.","Freefall");return;}
   if(pinned!="Entire display"){
   var found=Process.GetProcessesByName(pinned);
   pid=0;foreach(var p in found)using(p){try{if(p.MainWindowHandle!=IntPtr.Zero)pid=p.Id;}catch{}}
   if(pinned.Length==0||pinned=="Entire display"||pid==0||mode.SelectedIndex==3){MessageBox.Show(window,"Choose one open app under Share. Use Background to act or Dry-run to preview.","Hands-free");return;}
   }else if(!simple||mode.SelectedIndex==2){MessageBox.Show(window,"Use Voice view and choose Whole desktop.","Freefall");return;}
   if(Cloud&&key.Password.Length==0){Pref("Models");return;}if(!Chat&&Vendor>1&&string.IsNullOrWhiteSpace(model.Text)){Pref("Models");return;}
   string msg="Listen for up to 6 minutes using local Whisper. While listening, nearby voices can trigger tasks.\n\n"+provider.Text+"  •  "+pinned+"  •  "+mode.Text+"\n\n"+(Vendor==1?"Offline commands only.":"Spoken tasks, screenshots and accessible text from this app will go to "+provider.Text+". Usage charges may apply.")+"\n\n"+(mode.SelectedIndex==2?"Allow automatic clicks, typing and scrolling in this app.":"This mode does not post input.")+"\n\nSay “stop” while listening or press F8 to end. Start hands-free?";
   if(pinned=="Entire display")msg="Share your primary screen across apps with "+provider.Text+" for up to 6 minutes?\n\n"+(Vendor==1?"Offline commands run locally.":"Screenshots, available on-screen text and transcribed commands will be processed by "+provider.Text+". Account usage applies.")+"\n\n"+(Whole?"Freefall can move your real mouse, switch apps, click and type. Nearby speech may trigger actions. Close private content and supervise every step.":"Read-only preview.")+"\n\nLocal microphone and spoken replies. Press F8 to end, or say “stop” when listening.";
   if(MessageBox.Show(window,msg,"Freefall • Hands-free",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
   if(!RegisterHotKey(handle,4710,0x4000,0x77)){MessageBox.Show(window,"F8 is in use. Free it before using hands-free.","Freefall");return;}
   hands=true;epoch++;until=DateTime.UtcNow.AddMinutes(6);
   B("Hands").Content="Stop  ·  F8";Find<StackPanel>("Inputs").IsEnabled=false;
   foreach(var n in new[]{"All","HistoryBtn","Hide","Prefs","Gear","Source","Recent","Extras"})Find<FrameworkElement>(n).IsEnabled=false;
   if(Whole){window.WindowState=WindowState.Minimized;Badge(true);}
   Hear(epoch);
 }
 void VoiceOff(){
   if(!hands)return;
   hands=false;epoch++;Badge(false);if(window.WindowState==WindowState.Minimized)window.WindowState=WindowState.Normal;UnregisterHotKey(handle,4710);
   if(capture!=null)try{capture.Kill();}catch{}
   Stop();if(speaker!=null)speaker.SpeakAsyncCancelAll();
   B("Hands").Content="Start voice";T("HandsInfo").Text="Speak one command at a time.";
   Find<StackPanel>("Inputs").IsEnabled=process==null;
   foreach(var n in new[]{"All","HistoryBtn","Hide","Prefs","Gear","Source","Recent","Extras"})Find<FrameworkElement>(n).IsEnabled=true;
   State("Voice off","#858C9B");SimpleRefresh();
 }
 async void Hear(int token){
   if(!hands||token!=epoch)return;
   try{
    await Task.Delay(380);
    while(hands&&epoch==token&&speaker!=null&&speaker.State==System.Speech.Synthesis.SynthesizerState.Speaking)await Task.Delay(200);
    if(!hands||epoch!=token)return;
    if(!Pinned()||DateTime.UtcNow>=until){VoiceOff();return;}
    string lang=codes[Math.Max(0,Find<ComboBox>("Language").SelectedIndex)];
    var psi=new ProcessStartInfo(FileAt(@"brain\python\python.exe"),@"-I -B source\listen.py "+lang){UseShellExecute=false,WorkingDirectory=root,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,CreateNoWindow=true};
    if(badgeText!=null)badgeText.Text="●  Freefall   ·   Listening    F8 to stop";State("Listening","#FF6029");SimpleRefresh();T("HandsInfo").Text="Listening… Say “stop” to end.";
    using(var child=Process.Start(psi)){
      capture=child;
      var output=child.StandardOutput.ReadToEndAsync();child.BeginErrorReadLine();
      await Task.Run(()=>child.WaitForExit());
      if(!hands||epoch!=token)return;
      capture=null;
      if(child.ExitCode!=0)throw new IOException("Check your default microphone, its Windows permissions and the bundled Whisper files.");
      var words=(await output).Trim();
      if(words==""){Hear(token);return;}
      var command=Phrase(words);
      if(command==null||!Pinned()||DateTime.UtcNow>=until){VoiceOff();return;}
      if(badgeText!=null)badgeText.Text="●  Freefall   ·   Working    F8 to stop";T("Spoken").Text="“"+words+"”";task.Text=command;T("HandsInfo").Text="Heard “"+words+"”";Start();
      if(process==null)VoiceOff();
    }
   }catch(Exception ex){if(hands&&token==epoch){VoiceOff();MessageBox.Show(window,ex.Message,"Voice paused");}}
 }
}