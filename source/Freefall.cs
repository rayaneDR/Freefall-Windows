using System;
using System.IO;
using System.Text;
using System.Diagnostics;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Markup;


partial class Launcher {
    static readonly string root=AppDomain.CurrentDomain.BaseDirectory;
    static string FileAt(string name){return Path.Combine(root,name);}
    readonly string[] vendors={"demo","shortcuts","ollama","lmstudio","openai","anthropic","gemini","openrouter","chatgpt","deepseek"};
    readonly string[] models={"","","qwen3-vl:4b","","gpt-5.4","claude-haiku-5.5","gemini-3.1-flash-lite","anthropic/claude-haiku-5.5","","deepseek-flash"};
    readonly string[] modes={"dry-run","guide","background","drive"};
    Window window;
    Button run,voice;
    ComboBox provider,mode,target;
    TextBox model,task,log;
    PasswordBox key;
    TextBlock status;
    Process process;
    Process engine;StreamWriter writer;
    string testDir;
    int result=-1;
    bool stopping,live;
    T Find<T>(string name) where T:class {return (T)window.FindName(name);}
    int Vendor {get{return provider.SelectedIndex;}}
    bool Demo {get{return Vendor==0;}}
    void Note(string text){if(text.StartsWith("OK ")||text.StartsWith("FAIL ")){
      Find<StackPanel>("Steps").Children.Add(new TextBlock{Text=(text.StartsWith("OK")?"✓   ":"×   ")+text.Substring(6).Trim(),Margin=new Thickness(0,4,0,4),FontSize=13,TextWrapping=TextWrapping.Wrap});
    }else if(!text.StartsWith("Connected to")&&!text.StartsWith("Processing on"))T("Answer").Text=text;
    log.AppendText(text+Environment.NewLine);log.ScrollToEnd();}
    void State(string title,string color){
        status.Text=title;if(simple)SimpleRefresh();
        Find<System.Windows.Shapes.Ellipse>("Dot").Fill=(Brush)new BrushConverter().ConvertFromString(color);
    }
    void Refresh(){
        string old=target.Text;
        var names=new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var p in Process.GetProcesses()){
            using(p) try{
                if(p.MainWindowHandle!=IntPtr.Zero && p.ProcessName!="Freefall" && p.ProcessName!="ApplicationFrameHost" && p.ProcessName!="WindowsTerminal") names.Add(p.ProcessName);
            }catch(Exception){}
        }
        target.ItemsSource=new[]{"Entire display"}.Concat(names).ToArray();
        target.Text=old;
    }

    string[] panes={"General","Voice","Models","Safety","Shortcuts","Privacy","About"};
    Button B(string n){return Find<Button>(n);}
    TextBlock T(string n){return Find<TextBlock>(n);}
    CheckBox C(string n){return Find<CheckBox>(n);}
    void Show(string n,bool on){Find<FrameworkElement>(n).Visibility=on?Visibility.Visible:Visibility.Collapsed;}
    string[] buttons={"Dry","Guide","BackgroundMode","Drive"};
    void Options(){
      if(Vendor<0)return;
      for(int i=0;i<4;i++){
       B(buttons[i]).Background=i==mode.SelectedIndex?(Brush)window.FindResource("Base"):Brushes.Transparent;
       B(buttons[i]).Foreground=(Brush)window.FindResource(i==mode.SelectedIndex?"Ink":"Soft");
       B(buttons[i]).IsEnabled=i==0||(!Demo && (i!=3||Vendor>1&&C("DriveConsent").IsChecked==true));
      }
      Show("HandsRow",!Demo);Show("Scope",!Demo);if(simple&&Demo){simple=false;Page("Home");}Show("Secret",Cloud);Show("ModelRow",Vendor>=2&&!Chat);
      Show("Welcome",Demo&&Find<StackPanel>("Now").Visibility!=Visibility.Visible);
      Show("Prompt",task.Text.Length==0);
      T("TalkHint").Text=talkKey==0?"Click the mic to dictate":"Hold "+Find<ComboBox>("Hotkey").Text+" to talk from any app";
      T("Hint").Text=Demo?"Demo plans the steps and clicks nothing.":new[]{"Plans steps without clicking or typing.","Shows guidance without posting input.","Works inside the target app. Your pointer stays put.","Moves your pointer and types in the shared app."}[mode.SelectedIndex];
      B("Source").Content=Demo?"Demo":Chat?"ChatGPT":Vendor==1?"Offline":vendors[Vendor];
      run.Content=Demo?"Demo":task.Text.Length==0?"Talk":"Run ↵";
      T("ProviderHelp").Text=Chat?"Uses your signed-in Microsoft Store Codex app with the ChatGPT plan.":Demo?"A simulated desktop. No API key required.":Vendor==1?"Try “scroll down” or “type hello” in an open app.":Vendor<4?"Start your local vision server and enter the model ID.":"Use a vision model. Remembering your key is optional.";
    }
    void Change(){
      C("Remember").IsChecked=false;key.Clear();model.Text=models[Vendor];mode.SelectedIndex=0;task.Clear();Show("Now",false);Options();if(!Demo)Refresh();
    }
    System.Windows.Forms.NotifyIcon tray;
    void Panel(){
      var theme=Find<ComboBox>("Theme"); theme.ItemsSource=new[]{"Light","Dark"};
      theme.SelectionChanged+=(a,e)=>{
        var colors=theme.SelectedIndex==1?new[]{"#F2F3F7","#B5BAC6","#A2A7B3","#1E2027","#15171D","#383B42"}:new[]{"#17191F","#555C6D","#858C9B","#FFFFFF","#F1F2F4","#DFE0E4"};
        int i=0;foreach(string k in new[]{"Ink","Soft","Muted","Base","Low","Line"})window.Resources[k]=new BrushConverter().ConvertFromString(colors[i++]); Options();Recent();};
      theme.SelectedIndex=0;
      Desktop();B("Hands").Click+=(a,e)=>VoiceStart();
      foreach(var n in new[]{"Pick","Prefs","Gear","Source"})B(n).Click+=(a,e)=>{if(process==null&&!recording)Pref(n=="Gear"||n=="Prefs"?"General":"Models");};
      foreach(var n in new[]{"Done","Back","CloseReport"})B(n).Click+=(a,e)=>{Page("Home");Options();};
      foreach(var n in new[]{"All","HistoryBtn"})B(n).Click+=(a,e)=>Page("History");
      B("Quit").Click+=(a,e)=>window.Close();B("Hide").Click+=(a,e)=>window.Hide();
      B("Clear").Click+=(a,e)=>{history.Clear();Recent();};
      B("Dismiss").Click+=(a,e)=>{Show("Now",false);Options();};
      B("Details").Click+=(a,e)=>Page("Report");
      B("Live").Click+=(a,e)=>{
        if(Vendor!=4&&Vendor!=6){Pref("Models");T("ProviderHelp").Text="For Live, select OpenAI or Google Gemini, enter the API key and select one open app.";return;}
        if(mode.SelectedIndex==3||string.IsNullOrWhiteSpace(target.Text)||target.Text=="Entire display"||key.Password.Length==0){MessageBox.Show(window,"Select one app, supply a key and use Dry-run, Guide or Background.","Freefall Live");return;}
        Start(true);
      };
      B("Stop").Click+=(a,e)=>{if(hands)VoiceOff();else Stop();}; B("Try").Click+=(a,e)=>Start();
      B("Copy").Click+=(a,e)=>{try{Clipboard.SetText(T("Answer").Text);}catch{}};
      Find<TextBox>("Search").TextChanged+=(a,e)=>Recent();
      Find<DockPanel>("Header").MouseLeftButtonDown+=(a,e)=>window.DragMove();
      foreach(var n in buttons)B(n).Click+=(a,e)=>{mode.SelectedIndex=Array.IndexOf(buttons,n);Options();};
      C("Top").Click+=(a,e)=>window.Topmost=C("Top").IsChecked==true;
      C("DriveConsent").IsEnabled=File.Exists(FileAt(@"bin\freefall-desktop.exe"));
      T("DriveNote").Text="Requires the desktop client, a vision model and approval for each task. Press Esc twice to stop.";
      C("DriveConsent").Click+=(a,e)=>{mode.SelectedIndex=0;Options();};
      task.TextChanged+=(a,e)=>Options();
      task.KeyDown+=(a,e)=>{if(e.Key==System.Windows.Input.Key.Enter){e.Handled=true;Start();}};
      window.PreviewKeyDown+=(a,e)=>{if(e.Key==System.Windows.Input.Key.Escape){if(hands)VoiceOff();else if(recording)FinishVoice(false);else if(process==null)window.Hide();}};
      B("TestSpeech").Click+=(a,e)=>Speak("Freefall is ready.");
      var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(250)};
      timer.Tick+=(a,e)=>T("Clock").Text=watch.Elapsed.ToString(@"m\:ss");timer.Start();
      Find<ScrollViewer>("Viewport").MaxHeight=Math.Max(230,SystemParameters.WorkArea.Height-148);
      if(testDir!=null)return;
      tray=new System.Windows.Forms.NotifyIcon{Icon=new System.Drawing.Icon(FileAt(@"source\Freefall.ico")),Text="Freefall",Visible=true};
      tray.Click+=(a,e)=>{if(hands)VoiceOff();window.Show();window.WindowState=WindowState.Normal;window.Activate();};
      window.Closed+=(a,e)=>tray.Dispose();
    }
    System.Speech.Synthesis.SpeechSynthesizer speaker;
    void Speak(string s){try{if(speaker==null)speaker=new System.Speech.Synthesis.SpeechSynthesizer();speaker.Rate=(int)Find<Slider>("Rate").Value;speaker.SpeakAsyncCancelAll();speaker.SpeakAsync(s);}catch{State("Voice unavailable","#FF7544");}}

    Window drop;
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h,int i);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h,int i,int v);
    void Marker(double x,double y){
      if(testDir!=null||C("Buddy").IsChecked!=true||Whole)return;
      if(drop==null){
        drop=new Window{Width=44,Height=44,Topmost=true,ShowInTaskbar=false,ShowActivated=false,WindowStyle=WindowStyle.None,AllowsTransparency=true,Background=Brushes.Transparent,IsHitTestVisible=false,Owner=window};
        drop.Content=new System.Windows.Shapes.Path{Data=Geometry.Parse("M5 5 L28 12 C42 17 36 39 22 35 Q14 34 12 27 Z"),Stroke=Brushes.White,StrokeThickness=2,Fill=(Brush)window.FindResource("Flame")};
        drop.SourceInitialized+=(s,e)=>{var h=new System.Windows.Interop.WindowInteropHelper(drop).Handle;SetWindowLong(h,-20,GetWindowLong(h,-20)|0x08000020);};
      }
      if(drop.IsVisible && C("Motion").IsChecked!=true && process!=null){
        drop.BeginAnimation(Window.LeftProperty,new System.Windows.Media.Animation.DoubleAnimation(x,TimeSpan.FromMilliseconds(Flight)));
        drop.BeginAnimation(Window.TopProperty,new System.Windows.Media.Animation.DoubleAnimation(y,TimeSpan.FromMilliseconds(Flight)));
      }else{
        drop.BeginAnimation(Window.LeftProperty,null);drop.BeginAnimation(Window.TopProperty,null);
        drop.Left=x;drop.Top=y;drop.Show();
      }
    }
    void Event(string line){
      try{
        var d=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<Dictionary<string,object>>(line);
        string op=(string)d["op"];
        if(op=="live"){LiveSwitch(true);State("Live","#FA4060");T("Answer").Text="Listening and watching. Press Stop or Esc twice to end Live.";}
        if(op=="wire" && Convert.ToString(d["type"])=="say"){var payload=d["data"] as Dictionary<string,object>;if(payload!=null)T("Answer").Text=Convert.ToString(payload["text"]);}
        if(op=="wire" && Convert.ToString(d["type"])=="ink.draw")Guide(d);
        if(op=="confirm"){
          var yes=MessageBox.Show((string)d["summary"]+"\n\nAllow this step?","Freefall • Waiting for you",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No,MessageBoxOptions.DefaultDesktopOnly)==MessageBoxResult.Yes;
          if(process!=null)writer.WriteLine((yes?"ALLOW ":"DENY ")+d["ticket"]);
        }
        if(op=="action"){
          string action=(string)d["line"];State("Working","#FF6A35");
          if(!Demo){
              T("Answer").Text=action;
              var box=Find<StackPanel>("Steps");
              if(box.Children.Count>9)box.Children.RemoveAt(0);
              box.Children.Add(new TextBlock{Text="○    "+action,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,3,0,3),MaxHeight=56});
          }
          var m=System.Text.RegularExpressions.Regex.Match(action,@"^(move|click|point|scroll|double) (\d+) (\d+)");
          if(m.Success && !Demo){
            var a=(object[])d["map"];var r=(object[])a[0];var f=(object[])a[1];
            var v=PresentationSource.FromVisual(window).CompositionTarget.TransformFromDevice;
            Marker(v.M11*(Convert.ToDouble(r[0])+int.Parse(m.Groups[2].Value)*Convert.ToDouble(r[2])/Convert.ToDouble(f[0])),v.M22*(Convert.ToDouble(r[1])+int.Parse(m.Groups[3].Value)*Convert.ToDouble(r[3])/Convert.ToDouble(f[1])));
          }
        }
        if(op=="result"&&!Demo){
            var box=Find<StackPanel>("Steps");
            if(box.Children.Count>0){
              var latest=(TextBlock)box.Children[box.Children.Count-1];latest.Text=((bool)d["ok"]?"✓":"×")+latest.Text.Substring(1);
              if(!(bool)d["ok"])T("Answer").Text=Convert.ToString(d["error"]);
            }
        }
        if(op=="point"&&!Demo){var v=PresentationSource.FromVisual(window).CompositionTarget.TransformFromDevice;Marker(v.M11*Convert.ToDouble(d["x"]),v.M22*Convert.ToDouble(d["y"]));}
      }catch(Exception){}
    }
    void Stop(){
        if(process==null)return;
        stopping=true;
        try{if(!process.HasExited){var active=process;writer.WriteLine("STOP");}}catch(Exception e){Note(e.Message);}
    }
    void Output(Process from,string line){
        if(process!=from || line==null)return;
        if(line.StartsWith("RESULT ")){int n;if(int.TryParse(line.Substring(7),out n))result=n;End(from);return;}
        if(stopping)return;
        if(line.StartsWith("> @FF ")){Event(line.Substring(6));return;}
        
        if(line.StartsWith("SHARE? ")){
            if(hands){
                bool same=Pinned()&&DateTime.UtcNow<until&&(mode.SelectedIndex!=3||Whole);
                try{writer.WriteLine(same?"ALLOW":"DENY");}catch{VoiceOff();return;}
                if(!same)VoiceOff();else State("Working","#FF6029");
                return;
            }
            string summary=(live?"LIVE • Your microphone audio, selected app screen and text will stream to "+(Vendor==4?"OpenAI":"Google")+" until you stop or six minutes pass. API charges apply.\n\n":"")+provider.Text+"   /   "+mode.Text+"\n\nFreefall will read screenshots and accessible text from "+target.Text.Trim()+" and process your task.\n\n"+line.Substring(7)+"\n\n"+
                (mode.SelectedIndex>=2?"This mode can click, scroll and type in this app.":"This mode will not post input.")+
                "\n\nAllow sharing for this run?";
            bool yes=MessageBox.Show(window,summary,"Freefall  •  Review sharing",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes;
            if(process==from && !from.HasExited)try{writer.WriteLine(yes?"ALLOW":"DENY");}catch(IOException){}
            if(yes)State("Running  /  "+target.Text,"#FFAB81");
            return;
        }
        if(line.StartsWith("> session ") || line.StartsWith("> consent:") || line.StartsWith("> Freefall is sharing"))return;
        if(line.StartsWith("> brain verified:")){Note("Connected to the verified Freefall service.");return;}
        if(line.StartsWith("> hosted services: none")){Note("Processing on this PC.");return;}
        if(line.StartsWith("> "))line=line.Substring(2);
        var action=System.Text.RegularExpressions.Regex.Match(line,@"^c_0*(\d+) ok=(true|false)\s*(.*)$");
        if(action.Success && !Demo && Find<StackPanel>("Steps").Children.Count>0){log.AppendText(line+Environment.NewLine);return;}
        if(action.Success){
            int n=int.Parse(action.Groups[1].Value);
            string[] example={"Explain the dry run","Move to (640, 360)","Click at (640, 360)","Type “hello from Freefall”","Finish"};
            string label=Demo && n>0 && n<=5 ? example[n-1] : "Step "+n;
            line=(action.Groups[2].Value=="true"?"OK    ":"FAIL  ")+label+"  "+action.Groups[3].Value;
        }
        if(line.StartsWith("say: "))line=line.Substring(5);else if(line.StartsWith("log ")&&result!=1){log.AppendText(line+Environment.NewLine);return;}
        Note(line);
    }
    void End(Process owned){
        if(owned!=process)return;
        process=null;LiveSwitch(false);
        if(drop!=null)drop.Hide();if(ink!=null)ink.Hide();watch.Stop();Show("Stop",false);Show("Extras",true);
        if(result==3)T("Answer").Text=live?"Live ended.":"Cancelled.";if(result==0 && T("Answer").Text.StartsWith("Checking"))T("Answer").Text="Task finished.";
        if(C("Speak").IsChecked==true && result==0)Speak(T("Answer").Text);
        if(C("Keep").IsChecked==true){Remember();}
        
        bool ok=result==0 && !stopping;
        State(stopping?"Stopped":ok?"Done":result==3?"Cancelled":"Check the session output",ok?"#78DBC7":"#FFAB81");
        if(result==-1 && !stopping)Note("Session interrupted before a result was returned.");
        if(simple)T("Spoken").Text=T("Answer").Text;
        Find<StackPanel>("Inputs").IsEnabled=!hands;
        if(hands){if(ok||Vendor==1&&T("Answer").Text.Contains("needs a vision model"))Hear(epoch);else VoiceOff();}
        Options();
        if(testDir!=null){
            writer.WriteLine("EXIT");File.WriteAllText(Path.Combine(testDir,"smoke.txt"),log.Text);
            Snapshot("demo");Page("History");Snapshot("history");Pref("General");Snapshot("general");
            Application.Current.Shutdown(ok && log.Text.Contains("OK    Finish")?0:1);
        }
    }
    static string Flat(string s){return s.Replace('\r',' ').Replace('\n',' ').Trim();}
    void Start(bool startLive=false){
        if(mode.SelectedIndex==3&&target.Text=="Entire display"&&(!hands||!Whole)){MessageBox.Show(window,"Use Start voice in Whole desktop to approve this session.","Freefall");return;}if(recording || busySpeech)return;if(process!=null){Stop();return;}
        live=startLive;Show("Now",true);Show("Welcome",false);Show("Stop",false);Show("Extras",true);Find<StackPanel>("Steps").Children.Clear();T("Title").Text=live?"Live session":Demo?"Freefall demo":task.Text;
        if(!Demo && (string.IsNullOrWhiteSpace(target.Text)||(!live&&string.IsNullOrWhiteSpace(task.Text)))){Note("Choose an open app and enter a task.");return;}
        if(!Chat && Vendor>=2 && string.IsNullOrWhiteSpace(model.Text)){Note("Enter the model ID.");return;}
        if(Cloud && key.Password.Length==0){Note("Enter an API key for the selected provider.");return;}
        log.Clear();stopping=false;result=-1;
        if(engine==null || engine.HasExited){
        var psi=new ProcessStartInfo(FileAt(@"brain\python\python.exe"),@"-I -B source\desk.py");
        psi.WorkingDirectory=root;
        psi.CreateNoWindow=true;
        psi.UseShellExecute=false;
        psi.RedirectStandardInput=psi.RedirectStandardOutput=psi.RedirectStandardError=true;
        psi.StandardOutputEncoding=psi.StandardErrorEncoding=new UTF8Encoding(false);
        var child=new Process{StartInfo=psi};
        child.OutputDataReceived+=(s,e)=>window.Dispatcher.BeginInvoke(new Action(()=>Output(child,e.Data)));
        child.ErrorDataReceived+=(s,e)=>window.Dispatcher.BeginInvoke(new Action(()=>Output(child,e.Data)));

        try{
            child.Start();engine=child;
            child.BeginOutputReadLine();child.BeginErrorReadLine();
            writer=new StreamWriter(child.StandardInput.BaseStream,new UTF8Encoding(false)){AutoFlush=true};
            System.Threading.Tasks.Task.Run(()=>{
                child.WaitForExit();
                window.Dispatcher.BeginInvoke(new Action(()=>{if(engine==child){engine=null;if(process==child)End(child);}child.Dispose();}));
            });
        }catch(Exception e){engine=null;child.Dispose();Note(e.Message);State("Could not start","#FFAB81");return;}
        }
        try{
            process=engine;
            writer.WriteLine("TASK "+json.Serialize(new[]{vendors[Vendor],Flat(model.Text),modes[mode.SelectedIndex],Flat(target.Text),live?"Live":Demo?"hi":Flat(task.Text),Cloud?Flat(key.Password):"",live?"live":hands&&Whole?"pc"+Find<ComboBox>("Speed").SelectedIndex:"task"}));
            Find<StackPanel>("Inputs").IsEnabled=false;
            Show("Stop",true);Show("Extras",false);watch.Restart();Marker(window.Left+10,window.Top+38);
            Page("Home");State("Starting Freefall…","#FFAB81");
            Note(Demo?"Testing the simulated desktop…":"Checking the service before sharing…");
        }catch(Exception e){process=null;Note(e.Message);State("Try again","#FFAB81");}
    }
    void Snapshot(string name){
        var view=window;
        window.UpdateLayout();
        var bmp=new RenderTargetBitmap((int)view.ActualWidth,(int)view.ActualHeight,96,96,PixelFormats.Pbgra32);
        bmp.Render(view);
        var png=new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(bmp));
        using(var f=File.Create(Path.Combine(testDir,name+".png")))png.Save(f);
    }
    int Open(string[] args){
        using(var f=Assembly.GetExecutingAssembly().GetManifestResourceStream("Window.xaml")) window=(Window)XamlReader.Load(f);
        
        
        run=Find<Button>("Run");voice=Find<Button>("Dictate");
        target=Find<ComboBox>("Target");mode=new ComboBox();provider=Find<ComboBox>("Provider");
        key=Find<PasswordBox>("Key");model=Find<TextBox>("Model");task=Find<TextBox>("Task");
        log=Find<TextBox>("Log");status=Find<TextBlock>("Status");
        mode.ItemsSource=new[]{"Dry run","Guide","Background","Drive"};
        provider.ItemsSource=new[]{"Offline demo","Offline commands","Ollama  /  local","LM Studio  /  local","OpenAI","Anthropic","Google Gemini","OpenRouter","ChatGPT  /  Codex","DeepSeek"};
        provider.SelectionChanged+=(s,e)=>Change();
        mode.SelectionChanged+=(s,e)=>Options();
        provider.SelectedIndex=0;
        Find<Button>("Refresh").Click+=(s,e)=>Refresh();
        
        Find<Button>("Help").Click+=(s,e)=>{try{Process.Start(FileAt("Quick guide.txt"));}catch(Exception ex){Note(ex.Message);}};
        run.Click+=(s,e)=>{if(!Demo&&task.Text.Length==0)Listen();else Start();}; voice.Click+=(s,e)=>Listen();
        window.Closing+=(s,e)=>{VoiceOff();Stop();};
        if(args.Length==2 && args[0]=="--self-test"){
            testDir=args[1];window.ShowInTaskbar=false;window.ShowActivated=false;window.Left=-10000;
            bool trying=false;window.ContentRendered+=(s,e)=>{
                if(trying||process!=null || result>=0)return;trying=true;
                if(Phrase("افتح الحاسبة")!="open calculator"||Phrase("Scroll down on the page.")!="scroll down"||Phrase("هبط لتحت")!="scroll down"||Phrase("صافي")!=null)throw new Exception("Voice mapping failed");
                SimpleInit();Snapshot("talk");simple=false;provider.SelectedIndex=0;Page("Home");Setup();Snapshot("welcome");provider.SelectedIndex=4;Pref("Models");Snapshot("provider");Page("Home");
                provider.SelectedIndex=1;Snapshot("commands");provider.SelectedIndex=0;Start();
            };
        }
        Panel();Wire();return Application.Current.Run(window);
    }
    [STAThread] public static int Main(string[] args){
        var app=new Application();
        try{return new Launcher().Open(args);}
        catch(Exception e){
            if(args.Length==2 && args[0]=="--self-test")File.WriteAllText(Path.Combine(args[1],"error.txt"),e.ToString());
            else MessageBox.Show(e.Message,"Freefall");
            return 1;
        }
    }
}
