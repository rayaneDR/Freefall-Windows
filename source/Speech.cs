using System;
using System.IO;
using System.Text;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Windows.Media;
using System.Threading.Tasks;
partial class Launcher {
    [DllImport("winmm.dll",CharSet=CharSet.Unicode)]static extern int mciSendString(string cmd,StringBuilder result,int n,IntPtr handle);
    [DllImport("user32.dll")]static extern bool RegisterHotKey(IntPtr hwnd,int id,uint mod,uint vk);
    [DllImport("user32.dll")]static extern bool UnregisterHotKey(IntPtr hwnd,int id);
    [DllImport("user32.dll")]static extern short GetAsyncKeyState(int key);
    bool recording,busySpeech,held;
    DateTime began;
    IntPtr handle;
    int talkKey;
    DispatcherTimer ticker=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(65)};
    void Bind(){
        if(handle==IntPtr.Zero || testDir!=null)return;
        var i=Find<ComboBox>("Hotkey").SelectedIndex;
        UnregisterHotKey(handle,4705);
        talkKey=i==2?0x78:32;
        bool ok=i!=3 && RegisterHotKey(handle,4705,(uint)(0x4000|(i==0?2:i==1?6:0)),(uint)talkKey);
        T("HotkeyInfo").Text=i==3?"Push to talk is off. Click the mic to record.":ok?"Hold the shortcut in any app. Release it to transcribe.":"Shortcut unavailable. Choose another one.";
        if(!ok)talkKey=0;
        Options();
    }
    IntPtr Hook(IntPtr h,int m,IntPtr w,IntPtr l,ref bool handled){
        if(m==0x312&&w.ToInt32()==4710){VoiceOff();handled=true;return IntPtr.Zero;}
        if(!hands&&m==0x312 && w.ToInt32()==4705 && setup==null && process==null && !busySpeech && !recording){
            held=true;if(Whole)mode.SelectedIndex=0;simple=false;window.Show();Page("Home");Listen();handled=true;
        }
        return IntPtr.Zero;
    }
    void Wire(){
        Find<ComboBox>("Language").ItemsSource=languages;Find<ComboBox>("Language").SelectedIndex=0;
        var box=Find<ComboBox>("Hotkey");box.ItemsSource=new[]{"Ctrl + Space","Ctrl + Shift + Space","F9","Off"};box.SelectedIndex=0;
        C("Buddy").IsChecked=true;
        box.SelectionChanged+=(s,e)=>Bind();
        B("Again").Click+=(s,e)=>Setup();
        B("Done").Click+=(s,e)=>Save();
        window.SourceInitialized+=(s,e)=>{
            if(testDir!=null)return;
            handle=new WindowInteropHelper(window).Handle;
            HwndSource.FromHwnd(handle).AddHook(Hook);
        };
        if(testDir!=null)return;
        bool configured=Restore() && !Array.Exists(Environment.GetCommandLineArgs(),x=>x=="--setup");
        bool started=false;
        window.ContentRendered+=(s,e)=>{
            if(started)return; started=true;
            if(!Array.Exists(Environment.GetCommandLineArgs(),x=>x=="--setup"))SimpleInit();else if(!configured)Setup();
            Bind();ticker.Start();
        };
        ticker.Tick+=(s,e)=>{
            if(hands&&DateTime.UtcNow>=until)VoiceOff();
            if(recording&&((held&&(GetAsyncKeyState(talkKey)&0x8000)==0)||(DateTime.UtcNow-began).TotalSeconds>40)){FinishVoice(true);}
            if(setup!=null)return;
            if((C("Follow").IsChecked==true&&process==null&&!busySpeech)||recording){
                var p=System.Windows.Forms.Cursor.Position;
                var src=PresentationSource.FromVisual(window);
                if(src==null)return;
                var v=src.CompositionTarget.TransformFromDevice;
                Marker(p.X*v.M11+9,p.Y*v.M22+9);
            }
            else if(process==null && !busySpeech && drop!=null)drop.Hide();
        };
        window.Closing+=(s,e)=>{
            ticker.Stop();UnregisterHotKey(handle,4705);
            if(recording)FinishVoice(false);
            if(engine!=null)try{engine.StandardInput.WriteLine("EXIT");engine.StandardInput.Flush();}catch{}
            if(drop!=null)drop.Close();
            if(speaker!=null)speaker.Dispose();
        };
    }
    static void Mci(string cmd){
        int r=mciSendString(cmd,null,0,IntPtr.Zero);
        if(r!=0)throw new IOException("Could not access the microphone. Check Windows microphone permissions and the default input. ("+r+")");
    }
    void Listen(){
        if(recording){FinishVoice(true);return;}
        if(busySpeech||process!=null)return;
        try{
            if(speaker!=null)speaker.SpeakAsyncCancelAll();
            Mci("open new type waveaudio alias fftalk");
            Mci("set fftalk time format milliseconds");
            Mci("set fftalk channels 1 samplespersec 16000 bitspersample 16 alignment 2 bytespersec 32000");
            Mci("record fftalk");
            began=DateTime.UtcNow;recording=true;State("Listening","#FF6627");
            voice.Background=(Brush)new BrushConverter().ConvertFromString("#44FF6627");
            run.IsEnabled=false;
        }catch(Exception e){mciSendString("close fftalk",null,0,IntPtr.Zero);State("Microphone unavailable","#FA4060");held=false;MessageBox.Show(window,e.Message,"Freefall");}
    }
    string Transcribe(string file,string lang){
        var psi=new ProcessStartInfo(FileAt(@"voice\whisper-cli.exe"),"-nt -np -t 4 -l "+lang+" -m tiny.bin -f \""+file+"\""){
            WorkingDirectory=FileAt("voice"),RedirectStandardOutput=true,StandardOutputEncoding=Encoding.UTF8,CreateNoWindow=true,UseShellExecute=false};
        using(var p=Process.Start(psi)){
            if(!p.WaitForExit(60000)){p.Kill();throw new Exception("Local speech timed out.");}
            var result=p.StandardOutput.ReadToEnd().Trim();
            if(p.ExitCode!=0)throw new Exception("Check the Whisper files in the voice folder.");
            if(result.Length==0 || result=="[BLANK_AUDIO]")throw new Exception("No speech detected. Please try again.");
            return result;
        }
    }
    async void FinishVoice(bool accept){
        if(!recording)return;
        recording=held=false;
        voice.Background=Brushes.Transparent;
        string file=Path.Combine(Path.GetTempPath(),"Freefall-"+Guid.NewGuid().ToString("N")+".wav");
        try{
            Mci("stop fftalk");
            if(!accept || (DateTime.UtcNow-began).TotalMilliseconds<240){State("Ready","#35BD88");return;}
            Mci("save fftalk \""+file+"\"");Mci("close fftalk");
            State("Transcribing","#FF6627");busySpeech=true;
            string lang=codes[Math.Max(0,Find<ComboBox>("Language").SelectedIndex)];
            task.Text=await Task.Run(()=>Transcribe(file,lang));
            State("Review task","#35BD88");window.Activate();task.Focus();task.CaretIndex=task.Text.Length;
        }catch(Exception e){State("Try again","#FA4060");if(window.IsVisible)MessageBox.Show(window,e.Message,"Freefall");}
        finally{
            mciSendString("close fftalk",null,0,IntPtr.Zero);
            try{File.Delete(file);}catch{}
            busySpeech=false;run.IsEnabled=true;
        }
    }
}
