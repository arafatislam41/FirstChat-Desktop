using System.Windows.Automation;
using System.Windows.Controls.Primitives;
using System.Windows.Shapes;

namespace FirstChat;

public sealed partial class Shell
{
    Action? dashboardUpdate;
    int historyPage;
    string ResultLabel(Checkpoint s) => s.State != "COMPLETED" ? StateLabel(s.State)
        : s.Awaiting > 0 || s.Ambiguous ? L("Incomplete verification","যাচাই অসম্পূর্ণ")
        : s.Mode == "Import" ? L("Import complete","ফাইল আমদানি শেষ")
        : s.Mode == "Hybrid" ? L("Export and newer messages combined","ফাইল ও নতুন বার্তা মিলেছে")
        : s.UpdatedOnly ? L("Newer messages checked","নতুন অংশ যাচাই হয়েছে")
        : s.Protocol < 5 ? L("Earlier scan · legacy checks","আগের স্ক্যান · পুরোনো যাচাই")
        : StateLabel(s.State);

    void Home()
    {
        if (vm.Active is {Mode: not ("Count" or "Update" or "Scroll")})
        {
            Add(Box(Stack(T(L("Active task","চলতি কাজ"),18,Text,true),message!,
                Row(B(L("View task","কাজ দেখুন"),()=>Go(7),true),B(L("Stop and save","থামিয়ে সেভ করুন"),vm.Cancel)))));
            return;
        }
        var session = vm.DashboardSession();
        bool active = vm.Running;
        bool selected = !string.IsNullOrWhiteSpace(vm.Selected);
        bool resume = session is {Mode:"Count" or "Scroll"} && session.State != "COMPLETED";
        bool update = session is {State:"COMPLETED", Mode:"Count" or "Hybrid", Awaiting:0,
            Ambiguous:false, Latest.Length:>0};
        var title = T("",20,Text,true);
        AutomationProperties.SetLiveSetting(title,AutomationLiveSetting.Polite);
        var reason = T("",13,Muted);
        reason.Margin = new(0,5,8,0);
        var label = T("",11,Accent,true);
        label.Margin = new(0,0,0,4);
        var action = B("",() => {
            if (active) { vm.Pause(!vm.Paused); Update(); }
            else if (!selected) OpenBrowser();
            else if (resume) ResumeFrom(session!);
            else if (update) Begin("Update",id:session!.Id);
            else Begin("Count");
        },true);
        action.Name="DashboardAction";
        var more = active ? B(L("Stop and save","থামিয়ে সেভ করুন"),vm.Cancel)
            : B(selected ? L("Scan options","গণনার বিকল্প") : L("Import a file","ফাইল আমদানি"),()=>Go(2));
        var top = new DockPanel();
        var commands = Row(action,more);
        commands.MaxWidth = ActualWidth < 940 ? 172 : 430;
        commands.VerticalAlignment = VerticalAlignment.Center;
        DockPanel.SetDock(commands,Dock.Right);
        top.Children.Add(commands);
        top.Children.Add(Stack(label,title,reason));
        var banner = Box(top, pad:17);
        var bar = new Border {Width=5,CornerRadius=new(3), Background=Accent, Margin=new(0,2,14,2)};
        top.Children.Insert(0,bar);
        Add(banner);

        if (active || session != null)
        {
            var labels = new[]{L("Saved messages","সেভ করা বার্তা"), L("Sent by you","আপনার পাঠানো"),
                L("Received","পেয়েছেন"),L("Unknown sender","প্রেরক অজানা"),L("Pending checks","যাচাই বাকি")};
            var numbers = labels.Select((_,i)=>T("—",i==0?28:24,i==0?Accent:Text,true)).ToArray();
            var stats = new UniformGrid {Columns=5};
            for(int i=0;i<labels.Length;i++)
            {
                var cell=Stack(T(labels[i],12,Muted,true),numbers[i]);
                stats.Children.Add(new Border {Child=cell,BorderBrush=Line,BorderThickness=new(i==0?0:1,0,0,0),
                    Padding=new(i==0?0:13,2,3,0)});
            }
            Add(Box(stats,pad:16));

            var pace=T("",23,Accent,true);
            var last=T("",12,Muted);
            var elapsed=T("",13,Text,true);
            var graph=new UniformGrid {Rows=1,Height=60,Margin=new(0,9,0,8),VerticalAlignment=VerticalAlignment.Bottom};
            var period=T("",12,Muted);
            var date=T("",12,Muted);
            var speed = Stack(T(active? L("Counting speed","গণনার গতি") : L("Saved progress","সংরক্ষিত অগ্রগতি"),16,Text,true),
                pace,period,graph,elapsed,last,date);
            var types = Stack(T(L("Message types","বার্তার ধরন"),16,Text,true));
            var meters=new List<(Rectangle Bar,TextBlock Value)>();
            foreach (var name in new[]{L("With photos","ছবিযুক্ত"),L("Voice","ভয়েস"),L("Reels","রিল"),L("Links","লিংক")})
            {
                var row=new DockPanel { Margin=new(0,10,0,0) };
                var nameText=T(name,13,Muted); nameText.Width=88;
                var value=T("—",13,Text,true);value.MinWidth=56;value.TextAlignment=TextAlignment.Right;
                DockPanel.SetDock(value,Dock.Right);
                var meter=new Rectangle {Fill=Accent, RadiusX=4, RadiusY=4, RenderTransformOrigin=new(0,0.5)};
                row.Children.Add(nameText); row.Children.Add(value);
                row.Children.Add(new Border {Background=Line, Height=8, CornerRadius=new(4),Child=meter});
                types.Children.Add(row); meters.Add((meter,value));
            }
            var detail=Note(""); detail.Margin=new(0,14,0,0);
            types.Children.Add(detail);
            var panels=Even(2,Box(speed,pad:16),Box(types,pad:16));
            panels.SizeChanged+=(_,_)=>panels.Columns=panels.ActualWidth<605?1:2;
            stats.SizeChanged+=(_,_)=>stats.Columns=stats.ActualWidth<615?3:5;
            Add(panels);
            var check=Note("");
            Add(new Expander {Header=T(L("Coverage and recovery","যাচাই ও পুনরুদ্ধার"),14,Text,true),
                Content=check,IsExpanded=session?.Awaiting>0, Margin=new(0,0,12,9),Foreground=Text});
            dashboardUpdate = () =>
            {
                var s=vm.DashboardSession();
                if (s==null) return;
                long[] values=[s.Total,s.Mine,s.Other,s.Unknown,s.Awaiting];
                for(int i=0;i<values.Length;i++) numbers[i].Text=values[i].ToString("N0");
                numbers[4].Text=PendingLabel(s);
                numbers[4].Foreground = s.Awaiting>0 || s.State=="STALLED" ? Warning : Text;
                long[] counts = [s.PhotoMessages,s.Voices,s.Reels,s.Links];
                for(int i=0;i<counts.Length;i++)
                {
                    bool available = s.Protocol>=5 || i==1;
                    meters[i].Value.Text=available ? counts[i].ToString("N0") : "—";
                    meters[i].Bar.RenderTransform = new ScaleTransform(available ? (double)counts[i]/Math.Max(1,counts.Max()) : 0,1);
                }
                var photos=s.Protocol>=4 ? s.Photos.ToString("N0") : "—";
                detail.Text=L($"{photos} photo items  ·  {s.Calls:N0} calls excluded",$"{photos}টি ছবি  ·  {s.Calls:N0}টি কল আলাদা");
                var samples=vm.Activity();
                graph.Children.Clear();
                if(active)
                {
                    pace.Text=L($"{samples[^1]:N0} saved",$"{samples[^1]:N0}টি সেভ");
                    period.Text=L("Last 60 seconds  ·  up to 10 one-minute bars","শেষ ৬০ সেকেন্ড  ·  সর্বোচ্চ ১০ মিনিটের চিত্র");
                    graph.Columns=10;
                    double peak=Math.Max(1,samples.Max());
                    for(int i=0;i<10;i++)
                    {
                        int index=i-10+samples.Length;
                        var height=index<0 ? 0 : 56*samples[index]/peak;
                        graph.Children.Add(new Rectangle {VerticalAlignment=VerticalAlignment.Bottom,Height=Math.Max(2,height),
                            Fill=height==0?Line:Accent,RadiusX=3,RadiusY=3,Margin=new(1,0,4,0)});
                    }
                    AutomationProperties.SetName(graph,L("Saves per minute ","প্রতি মিনিটে সেভ ")+string.Join(", ",samples));
                }
                else
                {
                    graph.Visibility=Visibility.Collapsed;
                    pace.Text=TimeSpan.FromSeconds(s.Seconds).ToString("c");
                    period.Text=L("Total scan time","মোট সময়");
                }
                elapsed.Margin=new(0,active?0:12,0,3);
                elapsed.Text=active ? L("Elapsed   ","সময়   ")+TimeSpan.FromSeconds(s.Seconds).ToString("c")
                    : L("Saved batches   ","সেভ করা ব্যাচ   ")+s.Batches.ToString("N0");
                last.Text=L("Last save   ","শেষ সেভ   ")+(s.LastProgress==0?"—":DateTimeOffset.FromUnixTimeSeconds(s.LastProgress).ToLocalTime().ToString("g"));
                date.Text=L("Oldest dated   ","প্রাচীনতম তারিখ   ")+Date(s.Oldest);
                check.Text = (s.LastReview is { } review ? ReviewLabel(review)+"\n" : "")+
                    L($"Recovered {s.Recovered:N0}   ·   Type corrections {s.Corrections:N0}   ·   Gap checks {s.Gaps:N0}",
                    $"উদ্ধার {s.Recovered:N0}   ·   সংশোধন {s.Corrections:N0}   ·   ফাঁক যাচাই {s.Gaps:N0}")+
                    "\n"+L("Unknown senders are included. Pending checks are not added to the total.",
                    "অজানা প্রেরকের বার্তা মোটের অন্তর্ভুক্ত। যাচাই বাকি থাকলে তার জন্য আলাদা সংখ্যা যোগ হয় না।")+
                    "\n"+L("The original cutoff excludes later arrivals. Unavailable history cannot be verified.",
                    "স্ক্যান শুরুর পরের বার্তা আলাদা থাকে। অনুপলব্ধ ইতিহাস যাচাই করা যায় না।");
            };
        }
        var dataUpdate = dashboardUpdate;
        dashboardUpdate = () =>
        {
            var s = vm.DashboardSession();
            dataUpdate?.Invoke();
            string source = s?.Mode switch
            {
                "Import" => L("File import","ফাইল আমদানি"),
                "Hybrid" => L("Combined history","সম্মিলিত ইতিহাস"),
                "Live" => L("Loaded messages","লোড করা বার্তা"),
                _ => L("Message count","বার্তা গণনা")
            };
            bar.Background = s?.Awaiting > 0 || s?.State is "STALLED" or "FAILED" ? Warning : Accent;
            title.Text = active ? vm.Paused ? vm.PauseAcknowledged ? L("Paused","বিরতি") : L("Pausing safely…","বিরতি নেওয়া হচ্ছে…") :
                s?.History?.Reason==HistoryBlock.Offline ? L("Waiting for network","ইন্টারনেটের অপেক্ষা") :
                s?.History?.Reason==HistoryBlock.Syncing ? L("Syncing history","বার্তা সিঙ্ক হচ্ছে") :
                s?.History?.Reason==HistoryBlock.Loading ? L("Waiting for messages","বার্তা লোড হচ্ছে") :
                s?.Review != null ? L("Verifying saved history","সেভ করা অংশ যাচাই চলছে") :
                s?.Awaiting > 0 ? L("Checking missing rows","অসম্পূর্ণ বার্তা যাচাই চলছে") :
                L("Counting messages","গণনা চলছে")
                : vm.UpdateStopped && s?.Id == vm.Last?.Id && s!=null ? L("Update stopped","আপডেট থেমেছে")
                : s != null ? ResultLabel(s) : selected ? L("Ready to count","গণনার জন্য প্রস্তুত")
                    : L("Choose a conversation","চ্যাট বেছে নিন");
            label.Text = source + "    /    " + (s?.Mode=="Import" ? L("Local","স্থানীয়") : Label(vm.Selected??""));
            reason.Text = active && vm.Paused && !vm.PauseAcknowledged ? L("Waiting for the current operation to finish.","চলতি ধাপ শেষ হওয়ার অপেক্ষা চলছে।")
                : active ? message!.Text
                : s is {State:"STALLED",History.Reason:not HistoryBlock.None} ? HistoryLabel(s.History.Reason)
                : vm.Message is "WAITING_FOR_LOGIN" or "FAILED" || vm.Message.StartsWith("WAITING_FOR_LOGIN") ? message!.Text
                : vm.UpdateStopped && s?.Id == vm.Last?.Id && s!=null ? L("Previous result preserved. Review the chat before retrying.","আগের ফল সংরক্ষিত আছে। পুনরায় চেষ্টা করার আগে চ্যাট মিলিয়ে নিন।")
                : s is {State:"STALLED"} && vm.Last?.Id==s.Id && vm.Message.StartsWith("STALLED  ·  ") ? message!.Text
                : s?.LastReview is { } previous ? ReviewLabel(previous)
                : s?.Review!=null ? L("The saved total stays fixed until all prior records match.","আগের সব রেকর্ড না মেলা পর্যন্ত মোট স্থির থাকবে।")
                : s?.Awaiting>0 ? L("A message is unresolved. Resume in the original chat to recheck it.","একটি বার্তা নিশ্চিত হয়নি। একই চ্যাটে আবার চালিয়ে যাচাই করুন।")
                : resume ? L("Recheck the saved position before continuing.","আবার চালালে আগে সেভ করা অবস্থান মেলানো হবে।")
                : update ? L("Update checks newer messages. Recount for older edits.","আপডেটে নতুন বার্তা যোগ হবে। পুরোনো সম্পাদনার জন্য আবার গুনুন।")
                : s?.Mode=="Live" ? L("Only records loaded on screen were counted.","শুধু লোড করা বার্তা গণনা হয়েছে।")
                : L("Counting stays on this PC. Choose when to start.","গণনা এই পিসিতেই হয়। আপনি চাইলে তবেই কাজ শুরু হবে।");
            action.Content = active ? vm.Paused ? L("Resume","চালান") : L("Pause","বিরতি")
                : !selected ? L("Open Messenger","মেসেঞ্জার খুলুন") : resume ? (s?.Review!=null || s?.State=="STALLED" ? L("Verify and resume","যাচাই করে চালান") : L("Resume scan","আবার চালান"))
                : update ? L("Update new messages","নতুন বার্তা গুনুন") : L("Start counting","গণনা শুরু করুন");
        };
        var tools = Row();
        if(active) tools.Children.Add(B(L("Minimize to tray","ট্রেতে রাখুন"),HideAll));
        else
        {
            if (session != null)
                tools.Children.Add(B(L("View analysis","বিশ্লেষণ"),()=>{ vm.Viewing=session.Id; Go(5); }));
            if (selected) tools.Children.Add(B(L("Change chat","চ্যাট বদলান"),()=>OpenBrowser()));
            tools.Children.Add(B(L("Find first message","প্রথম বার্তা"),()=>Go(3)));
        }
        tools.Children.Add(B(L("Task manager","কাজের তালিকা"),()=>Go(7)));
        Add(tools);
        var meta = Row(status!,T("   ·   ",12,Muted),T(active && vm.Active?.LogText==true
            ? L("Text logging on","লেখার লগ চালু") : L("Local storage","স্থানীয় সংরক্ষণ"),12,Muted));
        meta.Margin = new(0,10,0,12);
        Add(meta);
        if (active) Add(resource!);
        if (!active)
        {
            var recent=vm.History.FirstOrDefault(s=>s.State=="COMPLETED");
            Add(T(L("Recent activity","সাম্প্রতিক কাজ"),18,null,true));
            if (recent != null) Add(Note(L("Last completed   ","সর্বশেষ সম্পন্ন   ")+When(recent)));
            History(3);
        }
    }

    Brush Warning => SystemParameters.HighContrast ? SystemColors.WindowTextBrush :
        Ink(dark ? "#FFD49B" : "#94480E");
}
