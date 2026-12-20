using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using System.Text;
using System.Windows;
using System.Windows.Markup;
using System.Reflection;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Animation;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Web.Script.Serialization;
partial class Launcher {
    readonly JavaScriptSerializer json=new JavaScriptSerializer();
    readonly string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Freefall.Windows");
    bool Cloud {get{return Vendor>=4&&!Chat;}}
    bool Chat {get{return Vendor==8;}}
    string[] languages={"Auto-detect","English","French","Arabic","Spanish","German","Portuguese","Italian","Chinese","Japanese","Hindi","Russian"};
    string[] codes={"auto","en","fr","ar","es","de","pt","it","zh","ja","hi","ru"};

    string settingsFile {get{return Path.Combine(folder,"settings.json");}}
    void Save(){
        if(testDir!=null)return;
        try{
            Directory.CreateDirectory(folder);
            var d=new Dictionary<string,object>{
                {"rate",(int)Find<Slider>("Rate").Value},{"drawing",C("Drawing").IsChecked==true},{"speed",Find<ComboBox>("Speed").SelectedIndex},{"provider",Vendor},{"model",model.Text},{"lang",Find<ComboBox>("Language").SelectedIndex},
                {"speak",C("Speak").IsChecked==true},{"dark",Find<ComboBox>("Theme").SelectedIndex==1},
                {"buddy",C("Buddy").IsChecked==true},{"follow",C("Follow").IsChecked==true},{"top",window.Topmost},
                {"keep",C("Keep").IsChecked==true},{"mode",mode.SelectedIndex==3?0:mode.SelectedIndex},
                {"shortcut",Find<ComboBox>("Hotkey").SelectedIndex},{"motion",C("Motion").IsChecked==true}
            };
            if(Cloud && C("Remember").IsChecked==true && !string.IsNullOrEmpty(key.Password))
                d["key"]=Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(key.Password),Encoding.UTF8.GetBytes(vendors[Vendor]),DataProtectionScope.CurrentUser));
            File.WriteAllText(settingsFile,json.Serialize(d));
        }catch(Exception){State("Settings not saved","#E83A5F");}
    }
    bool Restore(){
        if(testDir!=null || !File.Exists(settingsFile))return false;
        try{
            var d=json.Deserialize<Dictionary<string,object>>(File.ReadAllText(settingsFile));
            if(d.ContainsKey("drawing")){C("Drawing").IsChecked=(bool)d["drawing"];Find<Slider>("Rate").Value=(int)d["rate"];Find<ComboBox>("Speed").SelectedIndex=(int)d["speed"];}
            int i=(int)d["provider"];if(i<0 || i>=vendors.Length)return false;
            provider.SelectedIndex=i;model.Text=(string)d["model"];
            Find<ComboBox>("Language").SelectedIndex=Math.Max(0,(int)d["lang"]);
            Find<ComboBox>("Theme").SelectedIndex=(bool)d["dark"]?1:0;
            Find<ComboBox>("Hotkey").SelectedIndex=Math.Max(0,(int)d["shortcut"]);
            foreach(var n in new[]{"Speak","Buddy","Follow","Top","Keep","Motion"})C(n).IsChecked=(bool)d[n.ToLowerInvariant()];
            window.Topmost=C("Top").IsChecked==true;
            if(Cloud&&d.ContainsKey("key")){
              key.Password=Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String((string)d["key"]),Encoding.UTF8.GetBytes(vendors[Vendor]),DataProtectionScope.CurrentUser));
              C("Remember").IsChecked=true;
            }
            mode.SelectedIndex=Math.Max(0,Math.Min(2,(int)d["mode"]));
            return true;
        }catch{return false;}
    }
    Window setup;
    T W<T>(string n) where T:class{return (T)setup.FindName(n);}
    Button WB(string n){return W<Button>(n);}
    TextBlock WT(string n){return W<TextBlock>(n);}
    ComboBox WC(string n){return W<ComboBox>(n);}
    void V(string n,bool yes){W<FrameworkElement>(n).Visibility=yes?Visibility.Visible:Visibility.Collapsed;}
    int step;bool applying;
    string[] titles={"Pick your agent","What is sent, and to whom","Let Freefall see, hear and act","Talk to it","Try it safely"};
    string[] captions={"It plans every step. Use an account already on this PC, or set one up.","Nothing leaves this PC until you agree.","Choose what Freefall can use on Windows.","Pick a speech language. Answers appear written on screen.","Optional. A practice app, right here. Nothing outside Freefall is touched."};
    void Highlight(string name,bool on){
        var t=W<Border>(name);
        t.Background=(Brush)new BrushConverter().ConvertFromString(on?"#FFF3EE":"#F6F7F9");
        t.BorderBrush=(Brush)new BrushConverter().ConvertFromString(on?"#C93C12":"#D5D8DE");
    }
    void Choice(){
        int i=WC("Provider").SelectedIndex;
        if(i<0)return;
        W<TextBox>("Model").Text=models[i];
        W<PasswordBox>("Key").Clear();
        V("Model",i>=2&&i!=8);V("API",i>=4&&i!=8);
        Highlight("Account",i==8);Highlight("Trial",i==0);Highlight("Manual",i>0&&i!=8);
        WT("Selection").Text=i==8?"Uses the signed Codex app. Your subscription limits apply.":i==0?"A scripted preview. No account required.":i==1?"Instant actions like “scroll down” and “type hello” work without an AI model.":i<4?"Start your local server and enter its exact vision model ID.":"Paste your API key below. Provider charges may apply.";
        WT("Info").Text="Selected   ·   "+((string[])provider.ItemsSource)[i];
        WB("Use").Content=i==8?"✓  Selected":"Use ChatGPT";
        WB("Demo").Content=i==0?"✓   Demo model selected":"Just looking? Use the Demo model";
    }
    void Step(int i){
        step=i;int index=i<=1?0:i==2?1:i==3?2:3;
        var bar=W<StackPanel>("Pills");bar.Children.Clear();
        string[] tabs={"Agent","Permissions","Voice"};
        for(int x=0;x<3;x++)bar.Children.Add(new Border{Background=x==index?(Brush)new BrushConverter().ConvertFromString("#C93C12"):Brushes.Transparent,CornerRadius=new CornerRadius(16),Padding=new Thickness(12,6,12,6),Child=new TextBlock{Text=(x<index?"✓":(x+1).ToString())+"  "+tabs[x],Foreground=x==index?Brushes.White:Brushes.DimGray,FontWeight=FontWeights.SemiBold,FontSize=13}});
        string[] sections={"Agent","Share","Permissions","Voice","Practice"};
        foreach(string n in sections)V(n,n==sections[i]);
        V("Band",i==1||i==2||i==4);V("PrivacyArt",i==1);V("GrantArt",i==2);V("TestArt",i==4);
        V("Skip",i==0||i==3);W<Grid>("Band").Height=i==1?160:i==2?132:168;
        WT("Company").Text=WC("Provider").SelectedIndex<4?"This PC only":WC("Provider").SelectedIndex==8?"OpenAI":WC("Provider").Text;
        V("Back",i!=0);
        WT("Heading").Text=titles[i];WT("Caption").Text=captions[i];
        WB("Continue").Content=i==4?"Done":i==1?"I understand":"Continue";
        int v=WC("Provider").SelectedIndex;
        WT("Info").Text=i==0?"Selected   ·   "+WC("Provider").Text:i==4?"All three steps done. Practice is optional.":"";
        if(i==1){
            WT("Recipients").Text=v==0?"Demo sees only a simulated desktop. It never controls your apps.":v<4?"Your screenshots, selected app text and task stay on this PC. Verify your local model server’s settings.":"Your chosen app’s screenshots, accessible text and task will be shared with "+(v==8?"OpenAI through your ChatGPT account":WC("Provider").Text)+".";
            WC("Target").IsEnabled=v!=0;
        }
        if(i==4)WC("Mode").IsEnabled=v!=0;
        W<ScrollViewer>("Scroll").ScrollToTop();
    }
    void Next(){
        int i=WC("Provider").SelectedIndex;
        if(step==0 && i>=4&&i!=8 && W<PasswordBox>("Key").Password.Length==0){WT("Info").Text="Enter your API key or choose Offline commands.";return;}
        if(step==0 && i>=2&&i!=8 && string.IsNullOrWhiteSpace(W<TextBox>("Model").Text)){WT("Info").Text="Enter the model ID.";return;}
        if(step<4){Step(step+1);return;}
        applying=true;
        provider.SelectedIndex=i;
        model.Text=W<TextBox>("Model").Text;key.Password=W<PasswordBox>("Key").Password;
        C("Remember").IsChecked=W<CheckBox>("KeepKey").IsChecked;
        Find<ComboBox>("Language").SelectedIndex=WC("Language").SelectedIndex;
        C("Speak").IsChecked=W<CheckBox>("Speak").IsChecked;
        mode.SelectedIndex=i==0?0:WC("Mode").SelectedIndex;
        target.Text=WC("Target").SelectedIndex>0?WC("Target").Text:"";
        if(mode.SelectedIndex==2 && target.Text=="Entire display")target.Text="";
        Save();setup.Close();
    }
    async void Practice(){
        var w=setup;
        WB("PracticeGo").IsEnabled=false;
        var c=W<System.Windows.Shapes.Path>("Cursor");
        WT("Query").Text=""; WT("Result").Text="No search yet";
        c.BeginAnimation(Canvas.LeftProperty,new DoubleAnimation(87,32,TimeSpan.FromMilliseconds(380)));
        await System.Threading.Tasks.Task.Delay(420);
        foreach(var s in new[]{"J","Je","Jev"}){
            if(setup!=w)return;
            WT("Query").Text=s;await System.Threading.Tasks.Task.Delay(160);
        }
        c.BeginAnimation(Canvas.LeftProperty,new DoubleAnimation(262,TimeSpan.FromMilliseconds(420)));
        await System.Threading.Tasks.Task.Delay(530);
        if(setup!=w)return;
        WT("Result").Text="Found one result: Jev Lindqvist.";WB("PracticeGo").IsEnabled=true;WB("PracticeGo").Content="Run again";
    }
    void Fold(bool folded){V("Manual",!folded);WB("Expand").Content=(folded?"›":"⌄")+"   Configure manually";}
    async void CheckAccount(){
        var w=setup;WB("Check").IsEnabled=false;
        WT("AccountStatus").Text="Checking your sign-in…";
        bool ok=false;
        try{
            var psi=new ProcessStartInfo(FileAt(@"brain\python\python.exe"),@"-I -B source\apple_brain.py --check"){WorkingDirectory=root,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
            ok=await System.Threading.Tasks.Task.Run(()=>{using(var p=Process.Start(psi)){
                if(!p.WaitForExit(40000)){p.Kill();return false;}
                string data=p.StandardOutput.ReadToEnd();return p.ExitCode==0&&data.Contains("Login type: chatgpt")&&data.Contains("supported: True");
            }});
        }catch{}
        if(setup!=w)return;WB("Check").IsEnabled=true;
        WT("AccountStatus").Text=ok?"Signed in with your ChatGPT plan through Codex.":"Open the Microsoft Store Codex app and sign in first.";
    }
    void Setup(){
        if(process!=null||recording||busySpeech||setup!=null)return;
        applying=false;
        using(var f=Assembly.GetExecutingAssembly().GetManifestResourceStream("Setup.xaml"))setup=(Window)XamlReader.Load(f);
        setup.Height=Math.Min(700,SystemParameters.WorkArea.Height-12);
        setup.Width=Math.Min(720,SystemParameters.WorkArea.Width-16);
        WC("Provider").ItemsSource=provider.ItemsSource;
        WC("Provider").SelectionChanged+=(s,e)=>Choice();
        WC("Provider").SelectedIndex=testDir==null&&File.Exists(settingsFile)?Vendor:1;
        if(WC("Provider").SelectedIndex==Vendor){W<TextBox>("Model").Text=model.Text;W<PasswordBox>("Key").Password=key.Password;}
        W<CheckBox>("KeepKey").IsChecked=C("Remember").IsChecked;
        W<CheckBox>("Speak").IsChecked=C("Speak").IsChecked;
        WC("Language").ItemsSource=languages;WC("Language").SelectedIndex=Find<ComboBox>("Language").SelectedIndex;
        WC("Mode").ItemsSource=new[]{"Dry-run","Guide","Background"};WC("Mode").SelectedIndex=0;
        Refresh();
        WC("Target").ItemsSource=new[]{"Pick an app when I ask"}.Concat(target.Items.Cast<string>()).ToArray();WC("Target").SelectedIndex=0;
        WB("Back").Click+=(s,e)=>Step(Math.Max(0,step-1));WB("Continue").Click+=(s,e)=>Next();
        WB("Use").Click+=(s,e)=>WC("Provider").SelectedIndex=8;
        WB("Demo").Click+=(s,e)=>WC("Provider").SelectedIndex=0;
        WB("FirstLook").Click+=async(s,e)=>{
            var w=setup;WB("FirstLook").IsEnabled=false;
            try{
                var psi=new ProcessStartInfo(FileAt(@"brain\python\python.exe"),"-I -B -c \"from freefall.instant import match; assert match('scroll down',platform='windows').kind=='scroll'\""){UseShellExecute=false,CreateNoWindow=true};
                var p=Process.Start(psi);await System.Threading.Tasks.Task.Run(()=>p.WaitForExit());
                if(setup==w)WT("Info").Text=p.ExitCode==0?"“Scroll down” recognized. Dry run, nothing moved.":"Could not recognize the command.";
            }finally{if(setup==w)WB("FirstLook").IsEnabled=true;}
        };
        WB("PracticeGo").Click+=(s,e)=>Practice();
        WB("MicSettings").Click+=(s,e)=>{try{Process.Start("ms-settings:privacy-microphone");}catch{}};
        W<DockPanel>("Drag").MouseLeftButtonDown+=(s,e)=>setup.DragMove();
        WB("CloseSetup").Click+=(s,e)=>setup.Close();
        WB("Check").Click+=(s,e)=>CheckAccount();
        WB("Skip").Click+=(s,e)=>{if(step==0)WC("Provider").SelectedIndex=1;Step(step==0?1:4);};
        setup.PreviewKeyDown+=(s,e)=>{if(e.Key==System.Windows.Input.Key.Escape&&step>0){Step(step-1);e.Handled=true;}};
        WC("Target").SelectionChanged+=(s,e)=>WT("SharedLabel").Text=WC("Target").SelectedIndex<1?"One app":WC("Target").SelectedIndex==1?"Your screen":"Only "+(string)WC("Target").SelectedItem;
        WB("Expand").Click+=(s,e)=>Fold(W<Border>("Manual").Visibility==Visibility.Visible);
        foreach(var k in new[]{2,4,5,6,7,9})WB("Opt"+k).Click+=(s,e)=>WC("Provider").SelectedIndex=k;
        WB("Use").Click+=(s,e)=>Fold(true);
        WB("Demo").Click+=(s,e)=>Fold(true);
        if(testDir==null)CheckAccount();else WT("AccountStatus").Text="Use your ChatGPT plan through the Codex app.";
        Step(0);
        if(testDir!=null){
          setup.WindowStartupLocation=WindowStartupLocation.Manual;setup.Left=-10000;setup.ShowActivated=false;setup.ShowInTaskbar=false;
          setup.Show();
          for(int i=0;i<5;i++){
            Step(i);setup.UpdateLayout();
            var bmp=new RenderTargetBitmap((int)setup.ActualWidth,(int)setup.ActualHeight,96,96,PixelFormats.Pbgra32);
            bmp.Render(setup);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
            using(var f=File.Create(Path.Combine(testDir,"setup"+i+".png")))png.Save(f);
          }
          setup.Close();setup=null;return;
        }
        window.Hide();setup.ShowDialog();setup=null;
        if(!applying&&!File.Exists(settingsFile))provider.SelectedIndex=1;
        Page("Home");Options();window.Show();window.Activate();task.Focus();
    }

    Window ink;
    int version;
    async void Guide(Dictionary<string,object> d){
        if(testDir!=null||C("Drawing").IsChecked!=true)return;
        try{
            var a=(object[])d["map"];var r=(object[])a[0];var f=(object[])a[1];
            var data=(Dictionary<string,object>)d["data"];
            var p=(Dictionary<string,object>)data["params"];
            var shape=Convert.ToString(data["shape"]);
            var v=System.Windows.PresentationSource.FromVisual(window).CompositionTarget.TransformFromDevice;
            Func<string,double,double> get=(name,fallback)=>p.ContainsKey(name)?Convert.ToDouble(p[name]):fallback;
            double sx=v.M11*Convert.ToDouble(r[2])/Convert.ToDouble(f[0]);
            double sy=v.M22*Convert.ToDouble(r[3])/Convert.ToDouble(f[1]);
            double x=get("x",get("x1",0)),y=get("y",get("y1",0)),radius=get("r",get("radius",12));
            double width=get("w",get("width",2*radius)),height=get("h",get("height",2*radius));
            if(shape=="circle"){x-=radius;y-=radius;}
            if(ink==null){
                ink=new Window{WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,AllowsTransparency=true,ShowInTaskbar=false,ShowActivated=false,Topmost=true,Background=Brushes.Transparent,IsHitTestVisible=false,Owner=window};
                ink.SourceInitialized+=(s,e)=>{var h=new System.Windows.Interop.WindowInteropHelper(ink).Handle; SetWindowLong(h,-20,GetWindowLong(h,-20)|0x08000020);};
            }
            ink.Left=v.M11*Convert.ToDouble(r[0]);ink.Top=v.M22*Convert.ToDouble(r[1]);
            ink.Width=v.M11*Convert.ToDouble(r[2]);ink.Height=v.M22*Convert.ToDouble(r[3]);
            var canvas=new Canvas();
            System.Windows.Shapes.Shape item;
            if(shape=="arrow"||shape=="line"){
                double tx=get("x2",x+width)*sx,ty=get("y2",y+height)*sy;
                item=new System.Windows.Shapes.Line{X1=x*sx,Y1=y*sy,X2=tx,Y2=ty};
                Marker(ink.Left+tx,ink.Top+ty);
            }else{
                item=(shape=="circle"||shape=="ellipse")?(System.Windows.Shapes.Shape)new System.Windows.Shapes.Ellipse():new System.Windows.Shapes.Rectangle{RadiusX=6,RadiusY=6};
                item.Width=Math.Max(1,width*sx);item.Height=Math.Max(1,height*sy);
                if(shape=="highlight")item.Fill=new SolidColorBrush(Color.FromArgb(92,255,211,38));
                Canvas.SetLeft(item,x*sx);Canvas.SetTop(item,y*sy);
            }
            item.Stroke=Brushes.OrangeRed;item.StrokeThickness=3;canvas.Children.Add(item);ink.Content=canvas;ink.Show();
            var stamp=++version;await System.Threading.Tasks.Task.Delay(2200);if(stamp==version)ink.Hide();
        }catch(Exception){}
    }

}