using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Collections.Generic;
using System.Linq;
using System.Diagnostics;
partial class Launcher{
 Brush Paint(string name){return name.StartsWith("#")?(Brush)new BrushConverter().ConvertFromString(name):(Brush)window.FindResource(name);}
 bool simple;
 bool Whole {get{return simple&&target.Text=="Entire display"&&mode.SelectedIndex==3;}}
 void SimpleRefresh(){
   if(!simple)return;
   T("AppName").Text=target.Text=="Entire display"?"Whole desktop":string.IsNullOrWhiteSpace(target.Text)?"Choose an app":target.Text;
   B("AgentPick").Content=(Chat?"ChatGPT":Vendor==1?"Offline":vendors[Vendor])+"   ⌄";
   B("ActPick").Content=(Whole?"Drive":mode.Text)+"   ⌄";
   Find<StackPanel>("SimpleOptions").IsEnabled=!hands;
   Show("MicIcon",!hands);Show("StopIcon",hands);
   T("VoiceTitle").Text=hands?(status.Text=="Listening"?"Listening…":"Working…"):"Start voice";
   T("VoiceNote").Text=hands?"Tap to stop or press F8":Whole?"Talk to Freefall. Watch it work across apps.":target.Text.Length==0?"Choose an app, then tap the microphone.":mode.SelectedIndex==2?"Voice commands can click, scroll and type.":"Preview only. No clicks or typing.";
 }
 void Popup(Button b,IEnumerable<string> options,Action<string> choose){
  var menu=new ContextMenu{PlacementTarget=b,Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom,MaxHeight=360,MinWidth=b.ActualWidth};
  foreach(string a in options){var item=new MenuItem{Header=a,Padding=new Thickness(10,6,10,6)};item.Click+=(s,e)=>{choose(a);SimpleRefresh();};menu.Items.Add(item);}
  menu.IsOpen=true;
 }
 void SimpleInit(){
    simple=true;
    if(Demo||Vendor==1)provider.SelectedIndex=8;
    Refresh();target.Text="Entire display";mode.SelectedIndex=3;C("Speak").IsChecked=true;Page("Home");
 }
 void Page(string name){
   if(name=="Home"&&simple){if(mode.SelectedIndex==3&&target.Text!="Entire display")mode.SelectedIndex=0;name="Simple";}
   Show("Simple",name=="Simple");Show("Source",!simple);Show("SimpleToggle",name=="Home"||name=="Simple");
   B("SimpleToggle").Content=simple?"Full view":"Voice view";SimpleRefresh();
   foreach(string n in new[]{"Home","History","Settings","Report"})Show(n,name==n);
   var area=SystemParameters.WorkArea;double w=Math.Min(area.Width,name=="History"?810:name=="Settings"?730:390);
   if(window.IsLoaded&&testDir==null){
     double x=window.Left+(window.Width-w)/2;
     window.Left=Math.Max(area.Left,Math.Min(x,area.Right-w));
     window.Top=Math.Max(area.Top,Math.Min(window.Top,area.Bottom-560));
   }
   window.Width=w;Find<ScrollViewer>("Viewport").ScrollToTop();
   if(name=="History")Recent();
 }
 void Pref(string n){
   if(process!=null||recording||hands)return;
   Page("Settings");T("PaneTitle").Text=n;
   foreach(string k in panes)Show(k,n==k);
   foreach(Button b in Find<WrapPanel>("Tabs").Children)b.Background=(string)b.Tag==n?Paint("Base"):Brushes.Transparent;
   Find<ComboBox>("DefaultMode").SelectedIndex=mode.SelectedIndex;
 }
 void Desktop(){
   B("Orb").Click+=(a,e)=>{if(!hands&&target.Text==""){B("Apps").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));return;}VoiceStart();SimpleRefresh();};
   B("Apps").Click+=(a,e)=>{Refresh();Popup(B("Apps"),new[]{"Whole desktop"}.Concat(target.Items.Cast<string>().Skip(1)),x=>{target.Text=x=="Whole desktop"?"Entire display":x;mode.SelectedIndex=x=="Whole desktop"?3:2;});};
   B("AgentPick").Click+=(a,e)=>Popup(B("AgentPick"),new[]{"ChatGPT","Offline commands","More models…"},x=>{if(x=="More models…"){Pref("Models");return;}var old=target.Text;int previousMode=mode.SelectedIndex;provider.SelectedIndex=x=="ChatGPT"?8:1;target.Text=old;mode.SelectedIndex=previousMode;});
   B("ActPick").Click+=(a,e)=>Popup(B("ActPick"),new[]{target.Text=="Entire display"?"Drive":"Background","Dry run","Guide"},x=>mode.SelectedIndex=Array.IndexOf((string[])mode.ItemsSource,x));
   B("SimpleToggle").Click+=(a,e)=>{if(hands||process!=null||recording)return;if(simple){simple=false;if(mode.SelectedIndex==3)mode.SelectedIndex=0;}else if(!Demo){simple=true;if(mode.SelectedIndex==3)mode.SelectedIndex=0;}else{Pref("Models");return;}Page("Home");};
   string[] glyphs={"\ue713","\ue720","\ue950","\ue72e","\ue765","\ue72e","\ue946"};
   string[] colors={"#818794","#ff602c","#3989ec","#eeac2c","#898896","#2bb186","#858995"};
   int i=0;
   foreach(var n in panes){
    var row=new StackPanel{Orientation=Orientation.Horizontal,Width=126};
    row.Children.Add(new Border{Background=Paint(colors[i]),Width=21,Height=21,CornerRadius=new CornerRadius(5),Child=new TextBlock{Text=glyphs[i++],FontFamily=new FontFamily("Segoe MDL2 Assets"),Foreground=Brushes.White,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center}});
    row.Children.Add(new TextBlock{Text=n,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(9,0,0,0),FontSize=13});
    var b=new Button{Tag=n,Content=row,Padding=new Thickness(10,6,10,6),Margin=new Thickness(0,1,0,1)};
    b.Click+=(a,e)=>Pref(n);Find<WrapPanel>("Tabs").Children.Add(b);
   }
   var speed=Find<ComboBox>("Speed");speed.ItemsSource=new[]{"Slow","Normal","Fast"};speed.SelectedIndex=1;
   var m=Find<ComboBox>("DefaultMode");m.ItemsSource=mode.ItemsSource;
   m.SelectionChanged+=(a,e)=>{int x=m.SelectedIndex;if(x<0)return;if(x==mode.SelectedIndex)return;if(B(buttons[x]).IsEnabled)mode.SelectedIndex=x;else {m.SelectedIndex=mode.SelectedIndex;if(testDir==null)MessageBox.Show(window,x==3?"Choose a vision model and enable Drive in Safety.":"Pick a model in Models first.","Freefall");}};
   B("SetupAgain").Click+=(a,e)=>Setup();
   B("Reuse").Click+=(a,e)=>{if(current!=null&&process==null){task.Text=current.title;Page("Home");task.Focus();}};
   B("CopyRecord").Click+=(a,e)=>{if(current!=null)try{Clipboard.SetText(current.answer);}catch{}};
   C("Keep").Unchecked+=(a,e)=>{history.Clear();Recent();};
   window.SizeChanged+=(a,e)=>{if(testDir==null&&window.IsLoaded&&window.Top+window.ActualHeight>SystemParameters.WorkArea.Bottom)window.Top=Math.Max(SystemParameters.WorkArea.Top,SystemParameters.WorkArea.Bottom-window.ActualHeight);};
 }
 int Flight {get{return new[]{330,170,80}[Math.Max(0,Find<ComboBox>("Speed").SelectedIndex)];}}
 class Record{public string title,answer,meta;public DateTime time;public TimeSpan duration;public bool ok;public string[] steps;}
 List<Record> history=new List<Record>();Record current;
 Stopwatch watch=new Stopwatch();
 void Remember(){
   history.Insert(0,new Record{title=T("Title").Text,answer=T("Answer").Text,meta=provider.Text+"   ·   "+mode.Text,ok=result==0&&!stopping,time=DateTime.Now-watch.Elapsed,duration=watch.Elapsed,steps=Find<StackPanel>("Steps").Children.OfType<TextBlock>().Select(b=>b.Text).ToArray()});
   if(history.Count>50)history.RemoveAt(50);Recent();
 }
 void Detail(Record r){
   current=r;
   T("RecordTitle").Text=r==null?(history.Count>0?"No tasks match your search":"No tasks yet"):r.title;
   T("RecordMeta").Text=r==null?"":r.meta+"   ·   "+r.time.ToString("g")+"   ·   "+r.duration.TotalSeconds.ToString("0.0")+" s";
   T("RecordText").Text=r==null?"":r.answer;
   Show("Reuse",r!=null);Show("CopyRecord",r!=null);
   var list=Find<StackPanel>("RecordSteps");list.Children.Clear();
   if(r!=null)foreach(var s in r.steps)list.Children.Add(new Border{Padding=new Thickness(12,8,12,8),Margin=new Thickness(0,2,0,2),Background=Paint("Low"),CornerRadius=new CornerRadius(7),Child=new TextBlock{Text=s,TextWrapping=TextWrapping.Wrap}});
 }
 void Recent(){
   var q=Find<TextBox>("Search").Text.Trim();
   Detail(history.FirstOrDefault(x=>x.title.IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0));
   foreach(var k in new[]{"Recent","Matches"}){
    var list=Find<StackPanel>(k);list.Children.Clear();bool recent=k=="Recent";string group="";
    foreach(var r in history.Where(x=>recent||x.title.IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0).Take(recent?3:50)){
      var g=r.time.Date==DateTime.Today?"Today":r.time.Date==DateTime.Today.AddDays(-1)?"Yesterday":"Earlier";
      if(!recent&&group!=g){group=g;list.Children.Add(new TextBlock{Text=g,Foreground=Paint("Muted"),Margin=new Thickness(4,8,0,6),FontWeight=FontWeights.SemiBold});}
      var row=new DockPanel{Width=recent?300:175};
      row.Children.Add(new TextBlock{Text=r.ok?"✓":"×",Width=21,Foreground=Paint(r.ok?"Brand":"#f04163"),FontWeight=FontWeights.Bold});
      var stamp=new TextBlock{Text=r.duration.TotalSeconds.ToString("0.0")+" s"+(recent?"   "+Math.Max(1,(int)(DateTime.Now-r.time).TotalMinutes)+" m":""),Foreground=Paint("Muted"),FontFamily=new FontFamily("Consolas")};
      DockPanel.SetDock(stamp,Dock.Right);row.Children.Add(stamp);
      row.Children.Add(new TextBlock{Text=r.title,Foreground=Paint("Ink"),FontSize=13,TextTrimming=TextTrimming.CharacterEllipsis});
      var b=new Button{Content=row,HorizontalAlignment=HorizontalAlignment.Left,ToolTip=r.title};
      b.Click+=(a,e)=>{if(recent){Find<TextBox>("Search").Clear();Page("History");}Detail(r);};list.Children.Add(b);
    }
    if(recent&&list.Children.Count==0)list.Children.Add(new TextBlock{Text="Nothing yet. Ask for something above.",Foreground=Paint("Soft"),Margin=new Thickness(0,5,0,4),FontSize=12});
   }
 }
 void LiveSwitch(bool on){
  Find<Border>("Switch").Background=Paint(on?"Brand":"#B4B6BF");
  Find<System.Windows.Shapes.Ellipse>("Thumb").HorizontalAlignment=on?HorizontalAlignment.Right:HorizontalAlignment.Left;
  T("LiveLabel").Text=on?"Listening and watching":"Talk while it watches and acts";
 }
}