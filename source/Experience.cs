using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;

namespace Prism;

// 2.4 desktop experience: deferred history writes, global hotkey, time-zone changes,
// live tray tooltip, per-provider context menus and CSV export.
public sealed partial class Widget
{
    // History used to be rewritten in full on the UI thread after every provider refresh
    // (up to ~8 MB each minute). Writes are now coalesced and run off the dispatcher.
    static readonly TimeSpan HistoryFlushInterval=TimeSpan.FromMinutes(5);
    DateTimeOffset historySavedAt,githubHistorySavedAt;bool historyDirty,githubHistoryDirty;
    Task historyWrites=Task.CompletedTask;readonly object historyGate=new();
    void QueueHistorySave(bool force=false)
    {
        historyDirty=true;var now=DateTimeOffset.UtcNow;if(!force&&now-historySavedAt<HistoryFlushInterval)return;
        historyDirty=false;historySavedAt=now;var snapshot=history.Snapshot();string path=HistoryPath;EnqueueWrite(()=>snapshot.Save(path));
    }
    void QueueGitHubHistorySave(bool force=false)
    {
        githubHistoryDirty=true;var now=DateTimeOffset.UtcNow;if(!force&&now-githubHistorySavedAt<HistoryFlushInterval)return;
        githubHistoryDirty=false;githubHistorySavedAt=now;var snapshot=new GitHubHistory{Version=githubHistory.Version,Samples=githubHistory.Samples.ToList()};string path=GitHubHistoryPath;EnqueueWrite(()=>snapshot.Save(path));
    }
    void EnqueueWrite(Action write){lock(historyGate)historyWrites=historyWrites.ContinueWith(_=>{try{write();}catch(IOException){}catch(UnauthorizedAccessException){}},TaskScheduler.Default);}
    /// <summary>Wait for queued history writes, so a clear or exit cannot be overwritten by an older snapshot.</summary>
    void FlushHistoryWrites(){Task pending;lock(historyGate)pending=historyWrites;try{pending.Wait(TimeSpan.FromSeconds(5));}catch(AggregateException){}}
    void FlushHistoryOnExit(){if(preview||selftest)return;if(historyDirty)QueueHistorySave(true);if(githubHistoryDirty)QueueGitHubHistorySave(true);FlushHistoryWrites();}

    const int HotkeyId=0x5052;bool hotkeyRegistered;
    public bool HotkeyAvailable=>hotkeyRegistered;
    /// <summary>Persisted state of the opt-in daily release check.</summary>
    public sealed class UpdateCheckState
    {
        public long CheckedAt {get;set;}
        public string Notified {get;set;}="";
        /// <summary>Whether a daily check is due; a failed check retries after three hours instead of a full day.</summary>
        public bool Due(DateTimeOffset now)=>CheckedAt>now.ToUnixTimeSeconds()||now.ToUnixTimeSeconds()-CheckedAt>=86_400;
        public void Failed(DateTimeOffset now)=>CheckedAt=now.ToUnixTimeSeconds()-86_400+3*3600;
        public static bool Verify()
        {
            var now=new DateTimeOffset(2026,12,1,12,0,0,TimeSpan.Zero);var state=new UpdateCheckState();
            bool ok=state.Due(now);state.CheckedAt=now.ToUnixTimeSeconds();ok&=!state.Due(now.AddHours(23))&&state.Due(now.AddHours(24));
            state.Failed(now);ok&=!state.Due(now.AddHours(2))&&state.Due(now.AddHours(3));
            state.CheckedAt=now.AddDays(5).ToUnixTimeSeconds();ok&=state.Due(now); // A clock moved backwards must not block checks for days.
            return ok;
        }
    }
    System.Windows.Threading.DispatcherTimer? updateTimer;bool updateChecking;
    void InitializeUpdateChecks()
    {
        // Hourly tick; the persisted state limits real GitHub requests to one a day while the user has opted in.
        updateTimer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromHours(1)};updateTimer.Tick+=async(_,_)=>await CheckForUpdatesInBackground();updateTimer.Start();
        var first=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMinutes(2)};first.Tick+=async(_,_)=>{first.Stop();await CheckForUpdatesInBackground();};first.Start();
    }
    async Task CheckForUpdatesInBackground()
    {
        if(!preferences.AutoUpdateCheck||updateChecking||closed)return;
        string path=System.IO.Path.Combine(Data,"update-check.json");var state=LocalJson.Load<UpdateCheckState>(path)??new();var now=DateTimeOffset.UtcNow;
        if(!state.Due(now))return;
        updateChecking=true;
        try{
            using var client=new ReleaseUpdates();var release=await client.Check(CancellationToken.None);state.CheckedAt=now.ToUnixTimeSeconds();
            var current=typeof(Widget).Assembly.GetName().Version!;
            if(!closed&&release.Version>new Version(current.Major,current.Minor,current.Build)&&state.Notified!=release.Version.ToString()
               &&DeliverNotice("Prism update available",new[]{L.F("Prism {0} is available. Settings → Updates downloads and verifies it.",release.Version)},()=>OpenUrl(release.Page.AbsoluteUri),"Click for release notes"))
                state.Notified=release.Version.ToString();
        }
        catch(Exception e) when(e is System.Net.Http.HttpRequestException or IOException or OperationCanceledException or System.Text.Json.JsonException or InvalidOperationException or KeyNotFoundException){state.Failed(now);}
        finally{updateChecking=false;}
        try{LocalJson.Save(path,state);}catch(Exception e) when(e is IOException or UnauthorizedAccessException){}
    }
    void InitializeExperience()
    {
        ProviderCard.Use24Hour=preferences.Use24Hour;
        foreach(var (id,card) in cards){AttachProviderMenu(card.Element,id);if(metricTiles.TryGetValue(id,out var tile))AttachProviderMenu(tile.Element,id);}
        if(preview||selftest)return;
        InitializeUpdateChecks();
        SourceInitialized+=(_,_)=>{
            var handle=new WindowInteropHelper(this).Handle;
            // Ctrl+Alt+P shows or hides Prism from anywhere. If another app owns it, Prism keeps working without it.
            hotkeyRegistered=RegisterHotKey(handle,HotkeyId,0x0001|0x0002|0x4000,0x50);
            HwndSource.FromHwnd(handle)!.AddHook((IntPtr h,int message,IntPtr w,IntPtr l,ref bool handled)=>{
                if(message==0x0312&&w.ToInt32()==HotkeyId){Dispatcher.BeginInvoke(ToggleFromHotkey);handled=true;}
                // .NET caches the local time zone; refresh it when Windows reports a time or zone change.
                else if(message==0x001E)Dispatcher.BeginInvoke(()=>{TimeZoneInfo.ClearCachedData();UpdateClocks();RefreshDisplayedProviders();});
                return IntPtr.Zero;
            });
        };
        // Save while the window handle still exists; in Closed the monitor lookup falls back to the primary display.
        Closing+=(_,_)=>{SavePosition();if(hotkeyRegistered)UnregisterHotKey(new WindowInteropHelper(this).Handle,HotkeyId);FlushHistoryOnExit();};
    }
    void ToggleFromHotkey()
    {
        if(IsVisible&&WindowState==WindowState.Normal&&IsActive){if(tray is not null)HideToTray();else WindowState=WindowState.Minimized;}
        else ShowFromTray();
    }
    void UpdateTrayTip()
    {
        if(tray is null)return;
        var providers=WidgetPreferences.ProviderIds.Where(id=>id!="github"&&!preferences.DisabledProviders.Contains(id)&&cards.ContainsKey(id)&&cards[id].Remaining.HasValue).Select(id=>$"{ProviderName(id)} {cards[id].Remaining:0}%").ToArray();
        var lines=new List<string>{"Prism"};if(providers.Length>0)lines.Add(string.Join(" · ",providers));
        if(cpuReady&&memoryReady)lines.Add($"CPU {cpuValue.Text} · {L.T("Memory")} {ramValue.Text}");
        tray.SetTip(string.Join("\n",lines));
    }
    void AttachProviderMenu(FrameworkElement element,string id)
    {
        element.ContextMenu=new ContextMenu();
        element.ContextMenuOpening+=(_,_)=>{
            var menu=element.ContextMenu;menu.Items.Clear();string name=ProviderName(id);bool enabled=!preferences.DisabledProviders.Contains(id);
            void Item(string label,Action action,bool available=true){var item=new MenuItem{Header=label,IsEnabled=available,Padding=new Thickness(10,6,10,6)};item.Click+=(_,_)=>action();menu.Items.Add(item);}
            Item(L.F("Refresh {0}",name),async()=>{schedule.Reset(id);await UpdateProvider(id);},enabled&&!collecting.Contains(id));
            Item(L.T("Connection…"),()=>{if(id=="openrouter")ShowOpenRouter();else ShowConnection(id,name);});
            Item(L.T("Usage history"),ShowHistory);
            Item(L.T("Copy details"),()=>{string text=cards[id].Element.ToolTip?.ToString()??name;try{Clipboard.SetText(text.Replace("⁣",""));}catch(COMException){}});
            menu.Items.Add(new Separator());
            Item(L.T("Hide from dashboard"),()=>{
                var next=preferences.Copy();next.VisibleMetrics.Remove(id);
                try{next.Save(SettingsPath);preferences=next;ApplyMetricPreferences();AdaptLayout();}catch(Exception e) when(e is IOException or UnauthorizedAccessException){footer.Text=L.T("Could not save settings. Check folder access.");}
            });
        };
    }
    static string CsvCell(string value){if(value.Length>0&&"=+-@\t\r".Contains(value[0]))value="'"+value;return "\""+value.Replace("\"","\"\"")+"\"";}
    void ExportHistoryCsv(Window owner,string provider,string window,UsagePoint[] points,TextBlock status)
    {
        if(points.Length==0){status.Text=L.T("No readings to export.");return;}
        var invariant=CultureInfo.InvariantCulture;
        var dialog=new Microsoft.Win32.SaveFileDialog{Filter="CSV (*.csv)|*.csv",DefaultExt=".csv",AddExtension=true,FileName=$"prism-{string.Concat(provider.Where(char.IsLetterOrDigit)).ToLowerInvariant()}-{DateTime.Now.ToString("yyyyMMdd-HHmm",invariant)}.csv"};
        if(dialog.ShowDialog(owner)!=true)return;
        // Only provider, window, time and remaining percentage. Opaque account scopes are never exported.
        var csv=new StringBuilder("provider,window,captured_utc,captured_local,remaining_percent\r\n");
        foreach(var p in points){var at=DateTimeOffset.FromUnixTimeSeconds(p.At);csv.Append(CsvCell(provider)).Append(',').Append(CsvCell(window)).Append(',').Append(at.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ",invariant)).Append(',').Append(at.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss",invariant)).Append(',').Append(p.Remaining.ToString("0.##",invariant)).Append("\r\n");}
        try{File.WriteAllText(dialog.FileName,csv.ToString(),new UTF8Encoding(true));status.Text=L.F("Exported {0} samples.",points.Length);}
        catch(Exception e) when(e is IOException or UnauthorizedAccessException){status.Text=L.T("Could not export the file.");}
    }
    public static bool VerifyCsvCells()=>CsvCell("=SUM(A1)")=="\"'=SUM(A1)\""&&CsvCell("a\"b")=="\"a\"\"b\""&&CsvCell("Codex")=="\"Codex\"";
    [DllImport("user32.dll")]static extern bool RegisterHotKey(IntPtr window,int id,uint modifiers,uint key);
    [DllImport("user32.dll")]static extern bool UnregisterHotKey(IntPtr window,int id);
}
