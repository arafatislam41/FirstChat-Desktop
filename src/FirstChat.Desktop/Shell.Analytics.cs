using Microsoft.Win32;
using System.Windows.Shapes;
using System.Windows.Controls.Primitives;
namespace FirstChat;

public sealed partial class Shell
{
    Checkpoint? Chosen() => vm.History.FirstOrDefault(x => x.Id == vm.Viewing) ?? vm.History.FirstOrDefault(x => x.Total > 0);
    Task<Analytics> Compute(Checkpoint s, bool names) => Task.Run(() => { using var db = vm.Open(); return Analytics.Compute(db, s, names); });
    async void Insights()
    {
        var cp = Chosen();
        if (cp == null) { Section("No result yet", "এখনো ফল নেই", B(L("Count or import", "গণনা বা ইমপোর্ট"), () => Go(2), true)); return; }
        try
        {
            var container = body.Children.Count;
            Add(Note("Loading…"));
            var a = await Compute(cp, opt.Names);
            if (page != 5 || Chosen()?.Id != cp.Id || body.Children.Count < container + 1) return;
            body.Children.RemoveAt(container);
            Add(T(Label(cp.Thread) + "    ·    " + StateLabel(cp.State), 16, null, true), Note(a.Coverage)); Cards(cp);
            Add(Note($"{L("IDs awaiting confirmation", "আইডি যাচাই বাকি")} {cp.PendingCount}   ·   {L("Media corrections", "মিডিয়ার সংশোধন")} {cp.Corrections}   ·   {L("Photo items", "ছবি")} {cp.Photos}   ·   {L("Call events", "কল")} {cp.Calls}"));
            if (cp.Total == 0) { Add(Note("Navigation tasks do not produce counts.")); return; }
            var donut = new Canvas { Width = 148, Height = 148, Margin = new(0, 4, 16, 4) };
            Brush[] colors = [Ink("#10A999"), Ink("#588ADC"), Ink("#DF9942")];
            long[] values = [cp.Mine, cp.Other, cp.Unknown];
            double offset = 0;
            for (int i = 0; i < 3; i++)
            {
                if (values[i] == 0) continue;
                double frac = (double)values[i] / cp.Total;
                var ring = new Ellipse { Width = 134, Height = 134, Stroke = colors[i], StrokeThickness = 18, RenderTransformOrigin = new(.5, .5), RenderTransform = new RotateTransform(-90 + offset * 360) };
                if (frac < 1) ring.StrokeDashArray = new DoubleCollection { frac * Math.PI * 116 / 18, 100 };
                Canvas.SetTop(ring, 7); Canvas.SetLeft(ring, 7); donut.Children.Add(ring); offset += frac;
            }
            var pct = T($"{100.0 * cp.Mine / cp.Total:F1}%", 19, null, true); pct.TextAlignment = TextAlignment.Center; pct.Width = 148; Canvas.SetTop(pct, 59); donut.Children.Add(pct);
            var legend = Stack(T(L("Contribution", "অংশগ্রহণ"), 17, null, true));
            string[] labels = [L("You", "আপনি"), L("Received", "প্রাপ্ত"), L("Unknown", "অজানা")];
            for (int i = 0; i < 3; i++) legend.Children.Add(T($"●  {labels[i]}   {100.0 * values[i] / cp.Total:F1}%", 14, colors[i], true));
            legend.VerticalAlignment = VerticalAlignment.Center;
            Add(Even(2, Box(Row(donut, legend)), Box(Stack(T(L("Observation window", "সময়সীমা"), 17, null, true),
            Note($"{Date(cp.Oldest)}  →  {Date(cp.Newest)}"), T($"Dated   {a.Dated:N0}     /     {cp.Total:N0}"), T($"Active days   {a.Days.Count:N0}    ·    Streak   {a.LongestStreak}"), T($"Mean / active day   {a.AverageActiveDay?.ToString() ?? "—"}"), T($"Repeat observations   {cp.Duplicates + cp.SeenAgain:N0}")))));
            Add(Even(2, Bars(L("Message types", "বার্তার ধরন"), a.Types), Bars(L("Participants", "অংশগ্রহণকারী"), a.People)));
            if (a.Dated > 0)
            {
                Section("Activity · UTC", "সক্রিয়তা · UTC", Note($"Peak day   {a.PeakDay}   ·   Week   {a.PeakWeek}   ·   Month   {a.PeakMonth}   ·   Hour   {a.PeakHour}"),
                T($"Duration   {a.DurationDays} d      Longest gap   {a.LongestGapHours?.ToString() ?? "—"} h      Mean observed response   {a.ResponseMinutes?.ToString() ?? "—"} min"),
                Note("Responses are changes of known sender within 8 hours. Starts follow gaps of at least 8 hours. Missing timestamps are excluded."));
                Add(Even(2, Bars("Monthly · latest 12", a.Months, true), Bars("Yearly", a.Years, true)));
                Add(Even(2, Bars("By hour · UTC", a.Hours, true, 24), Bars("Conversation starts", a.Starts)));
                var panel = new UniformGrid { Rows = 7, Columns = 14, Height = 128 };
                var end = DateOnly.ParseExact(a.Days.Last().Key, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
                var max = a.Days.Values.Max();
                var path = new Polyline { Stroke = Accent, StrokeThickness = 2 };
                for (int d = 0; d < 98; d++)
                {
                    var key = end.AddDays(d - 97).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture); var n = a.Days.GetValueOrDefault(key);
                    panel.Children.Add(new Border { Margin = new(2), CornerRadius = new(3), Background = Accent, Opacity = .08 + .92 * Math.Sqrt((double)n / max), ToolTip = key + "   " + n });
                    path.Points.Add(new(d * 6, 115 - 110 * (double)n / max));
                }
                var graph = new Canvas { Width = 590, Height = 120 }; graph.Children.Add(path);
                Section("Daily volume · 98 days through last dated record", "শেষ তারিখ পর্যন্ত ৯৮ দিনের বার্তা", new Viewbox { Child = graph, Height = 130, Stretch = Stretch.Fill }, Note("Heatmap · 14 days per row. Blank days may be outside coverage."), panel);
            }
            if (a.Events.Count > 0) Add(Bars($"Events · known call duration {a.CallSeconds}s", a.Events));
            Add(B(L("Create report", "রিপোর্ট তৈরি"), () => Go(8), true));
        }
        catch { vm.Message = "Could not read this result."; Update(); }
    }
    Border Bars(string name, SortedDictionary<string, long> data, bool ordered = false, int take = 12)
    {
        var stack = Stack(T(name, 16, null, true));
        if (data.Count == 0) { stack.Children.Add(Note("—")); return Box(stack); }
        var rows = ordered ? data.TakeLast(take) : data.OrderByDescending(x => x.Value).Take(take);
        foreach (var (key, v) in rows)
        {
            if (v == 0) continue;
            var row = new DockPanel { Margin = new(0, 6, 0, 0) };
            var label = T(key, 12, Muted); label.Width = 114; DockPanel.SetDock(label, Dock.Left); row.Children.Add(label);
            var count = T(v.ToString("N0"), 12, null, true); count.Width = 72; count.TextAlignment = TextAlignment.Right; DockPanel.SetDock(count, Dock.Right); row.Children.Add(count);
            row.Children.Add(new ProgressBar { Value = v, Maximum = data.Values.Max(), Height = 7, BorderThickness = new(0), Background = Bg, Foreground = Accent });
            stack.Children.Add(row);
        }
        return Box(stack);
    }
    void Reports()
    {
        if (vm.History.Count == 0) { Add(Note(L("No data yet.", "এখনও কোনো ফলাফল নেই।"))); return; }
        var snapshots = vm.History.ToList();
        ComboBox Picker() => new() { ItemsSource = snapshots.Select(x => When(x) + "   " + Label(x.Thread) + "   " + x.Mode + "   " + x.Total).ToArray(), SelectedIndex = Math.Max(0, vm.History.FindIndex(x => x.Id == Chosen()?.Id)) };
        var first = Picker(); var second = Picker();
        var anon = new CheckBox { Content = L("Anonymous report", "নামবিহীন রিপোর্ট"), Foreground = Text, IsChecked = true, Margin = new(0, 8, 0, 12) };
        var row = Row();
        foreach (var ext in new[] { "PDF", "HTML", "CSV", "JSON", "XLSX" }) row.Children.Add(B(ext, async () =>
        {
            if (first.SelectedIndex<0 || vm.Running) { vm.Message=L("Wait for the current task to finish.","চলমান কাজ শেষ হওয়া পর্যন্ত অপেক্ষা করুন।"); Update(); return; }
            var s = snapshots[first.SelectedIndex];
            var d = new SaveFileDialog { FileName = "FirstChat-" + DateTime.Today.ToString("yyyy-MM-dd") + "." + ext.ToLowerInvariant(), DefaultExt = ext.ToLowerInvariant(), Filter = ext + "|*." + ext.ToLowerInvariant() };
            if (d.ShowDialog() != true) return;
            try
            {
                var a = await Compute(s, anon.IsChecked != true && opt.Names);
                await ReportFile.Write(d.FileName, a); vm.Message = L("Report saved", "রিপোর্ট সংরক্ষিত");
            }
            catch { vm.Message = "Could not save this report."; }
            Update();
        }));
        Section("Export a local report", "স্থানীয় রিপোর্ট", first, anon, row, Note(L("Reports contain totals, not message bodies. Named reports require saved names.", "রিপোর্টে বার্তার লেখা থাকে না। নাম দেখাতে আগে সংরক্ষণ চালু করুন।")));
        var diff = T("");
        Section("Compare two scans", "দুটির ফল তুলনা", second, B(L("Compare counts", "তুলনা"), () =>
        {
            var a = snapshots[first.SelectedIndex]; var b = snapshots[second.SelectedIndex];
            if (a.Thread!=b.Thread || a.State!="COMPLETED" || b.State!="COMPLETED")
            {
                diff.Text=L("Choose two completed counts for the same conversation.","একই চ্যাটের দুটি সম্পূর্ণ গণনা বাছুন।");
                return;
            }
            diff.Text = $"Δ  {a.Total - b.Total:+#;-#;0}     ·    Sent  {a.Mine - b.Mine:+#;-#;0}     ·    Received  {a.Other - b.Other:+#;-#;0}     ·    Unknown  {a.Unknown - b.Unknown:+#;-#;0}";
        }), diff, Note("Confirm both inputs cover the same conversation and period. A difference does not establish a counting error."));
    }
}
