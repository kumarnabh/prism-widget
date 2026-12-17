using System.IO;
using System.Text.Json;

namespace Prism;

public sealed class WidgetPreferences
{
    public static readonly string[] BaseMetricIds={"cpu","ram","disk","net","codex","cursor","opencode","claude"};
    public static readonly string[] ExtraMetricIds={"gpu","vram","frequency","battery","read","write"};
    public static readonly string[] ProviderIds=ProviderCatalog.All.Select(p=>p.Id).ToArray();
    public static readonly string[] MetricIds=BaseMetricIds.Concat(ProviderIds.Where(id=>id!="github")).Concat(ExtraMetricIds).Concat(GitHubCatalog.Ids).Distinct().ToArray();
    public List<string> GitHubDetailsOnly {get;set;}=new();
    public Dictionary<string,double> GitHubTargets {get;set;}=new();
    public List<string> GitHubAlertMetrics {get;set;}=new();
    public List<int> GitHubAlertPercents {get;set;}=new(){75,90,100};
    public List<string> DisabledProviders {get;set;}=ProviderCatalog.All.Where(p=>!p.Enabled).Select(p=>p.Id).ToList();
    public bool TrayEnabled {get;set;}=true;
    public bool SnapEdges {get;set;}=true;
    public bool HistoryEnabled {get;set;}=true;
    public bool LowQuotaEnabled {get;set;}=true;
    public bool ForecastEnabled {get;set;}=true;
    public bool CapacityAlerts {get;set;}=false;
    public bool ActiveProvidersOnly {get;set;}=false;
    public bool MinimizeToTray {get;set;}=true;
    /// <summary>Opt-in: look for a newer GitHub release at most once a day. Never downloads or installs.</summary>
    public bool AutoUpdateCheck {get;set;}=false;
    public string TaskbarMetric {get;set;}="ram";
    public int LowQuotaThreshold {get;set;}=20;
    public bool Use24Hour {get;set;}=true;
    public string Language {get;set;}="en";
    public string GlassTheme {get;set;}="aurora";
    public double Opacity {get;set;}=1;
    public List<string> MetricOrder {get;set;}=MetricIds.ToList();
    public List<string> VisibleMetrics {get;set;}=BaseMetricIds.ToList();
    public Dictionary<string,int> RefreshSeconds {get;set;}=ProviderCatalog.All.ToDictionary(p=>p.Id,p=>p.Interval);
    public void Normalize()
    {
        if(!new[]{"en","hi","es","fr"}.Contains(Language))Language="en";
        if(!Theme.Ids.Contains(GlassTheme))GlassTheme="aurora";
        if(!double.IsFinite(Opacity))Opacity=1;Opacity=Math.Clamp(Opacity,.65,1);
        LowQuotaThreshold=Math.Clamp(LowQuotaThreshold,1,50);
        if(!new[]{"none","cpu","ram","gpu","battery"}.Concat(ProviderIds.Where(id=>id!="github")).Contains(TaskbarMetric))TaskbarMetric="none";
        MetricOrder=(MetricOrder??new()).Where(MetricIds.Contains).Distinct().Concat(MetricIds).Distinct().ToList();
        VisibleMetrics=(VisibleMetrics??new()).Where(MetricIds.Contains).Distinct().ToList();
        DisabledProviders=(DisabledProviders??new()).Where(ProviderIds.Contains).Distinct().ToList();
        GitHubDetailsOnly=(GitHubDetailsOnly??new()).Where(GitHubCatalog.Ids.Contains).Distinct().ToList();
        GitHubTargets=(GitHubTargets??new()).Where(p=>GitHubCatalog.Ids.Contains(p.Key)&&GitHubCatalog.Get(p.Key).Category is not ("forecast" or "allowance")&&double.IsFinite(p.Value)&&p.Value>0&&p.Value<=1e12).ToDictionary(p=>p.Key,p=>p.Value);
        GitHubAlertMetrics=(GitHubAlertMetrics??new()).Where(GitHubTargets.ContainsKey).Distinct().ToList();
        GitHubAlertPercents=(GitHubAlertPercents??new()).Where(p=>p is 75 or 90 or 100).Distinct().Order().ToList();
        RefreshSeconds??=new();
        RefreshSeconds=ProviderIds.ToDictionary(id=>id,id=>Math.Clamp(RefreshSeconds.GetValueOrDefault(id,ProviderCatalog.Get(id).Interval),60,3600));
    }
    public WidgetPreferences Copy()=>JsonSerializer.Deserialize<WidgetPreferences>(JsonSerializer.Serialize(this))!;
    public static WidgetPreferences Load(string path){var p=LocalJson.Load<WidgetPreferences>(path)??new();p.Normalize();return p;}
    public void Save(string path){Normalize();LocalJson.Save(path,this);}
}

public static class LocalJson
{
    public static T? Load<T>(string path,int maxBytes=8_000_000)
    {
        try{if(!File.Exists(path)||new FileInfo(path).Length>maxBytes)return default;return JsonSerializer.Deserialize<T>(File.ReadAllText(path));}
        catch(JsonException){Preserve(path);return default;}
        catch(Exception e) when(e is IOException or UnauthorizedAccessException or ArgumentException){return default;}
    }
    // Keep one copy of an unreadable file before defaults overwrite it, so settings/history can be recovered by hand.
    static void Preserve(string path){try{string copy=path+".corrupt";if(!File.Exists(copy))File.Copy(path,copy);}catch(Exception e) when(e is IOException or UnauthorizedAccessException){}}
    public static void Save<T>(string path,T value)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            // Flush to disk before the rename: after a power loss the rename can otherwise survive without the contents.
            using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){JsonSerializer.Serialize(output,value);output.Flush(true);}
            File.Move(temp,path,true);
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }
}

public sealed class ProviderSchedule
{
    readonly Dictionary<string,DateTimeOffset> next=new(),last=new();
    public string[] Due(DateTimeOffset now,bool force=false)=>WidgetPreferences.ProviderIds.Where(id=>force||!next.TryGetValue(id,out var at)||at<=now).ToArray();
    public void Mark(IEnumerable<string> ids,DateTimeOffset now,WidgetPreferences settings){foreach(var id in ids){last[id]=now;next[id]=now.AddSeconds(settings.RefreshSeconds[id]);}}
    public int Remaining(string id,DateTimeOffset now)=>next.TryGetValue(id,out var at)?Math.Max(0,(int)Math.Ceiling((at-now).TotalSeconds)):0;
    public void Reset()=>next.Clear();
    /// <summary>Make one provider due on the next tick without relaunching every other worker.</summary>
    public void Reset(string id)=>next.Remove(id);
    /// <summary>Apply changed intervals relative to each provider's last start; unchanged providers keep their schedule.</summary>
    public void Apply(WidgetPreferences settings){foreach(var (id,at) in last)if(settings.RefreshSeconds.TryGetValue(id,out int seconds))next[id]=at.AddSeconds(seconds);}
}

public sealed record LayoutProfile(string Name,double Width,double Height,bool Compact,bool Pinned,double Opacity,List<string> Order,List<string> Visible,ClockPreferences Clocks,List<string>? GitHubDetailsOnly=null,string GlassTheme="aurora");
public sealed class ProfileStore
{
    public List<LayoutProfile> Items {get;set;}=new();
    public static ProfileStore Load(string path)
    {
        var result=LocalJson.Load<ProfileStore>(path,200_000)??new();
        result.Items=(result.Items??new()).Where(p=>p is not null&&!string.IsNullOrWhiteSpace(p.Name)&&p.Name.Length<=32&&!p.Name.Any(char.IsControl)&&double.IsFinite(p.Width)&&double.IsFinite(p.Height)&&double.IsFinite(p.Opacity)&&p.Order is not null&&p.Visible is not null&&p.Clocks is not null&&WorldClocks.Valid(p.Clocks.FirstZone)&&WorldClocks.Valid(p.Clocks.SecondZone)).DistinctBy(p=>p.Name,StringComparer.OrdinalIgnoreCase).Take(20).Select(p=>p with{Clocks=p.Clocks with{FirstLabel=WorldClocks.Label(p.Clocks.FirstLabel,p.Clocks.FirstZone),SecondLabel=WorldClocks.Label(p.Clocks.SecondLabel,p.Clocks.SecondZone)}}).ToList();
        return result;
    }
    public void Save(string path)=>LocalJson.Save(path,this);
}
