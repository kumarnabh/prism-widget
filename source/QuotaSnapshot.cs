using System.Text.Json;

namespace Prism;

public static class QuotaDisplay
{
    public static string Missing(string state)=>L.T(state switch{
        "Connect"=>"Connect", "Permission"=>"No access", "Disabled"=>"Disabled",
        "Waiting"=>"Waiting", "Error" or "Unavailable"=>"Retry", _=>"Unknown"});
}

public sealed record QuotaWindow(string Label,double Remaining,DateTimeOffset? Reset,string Id="",bool Rolling=false);
public sealed record QuotaSnapshot(string Status,string Source,string Detail,DateTimeOffset? Captured,IReadOnlyList<QuotaWindow> Windows,string Scope="")
{
    public double? Remaining=>Windows.Count==0?null:Windows.Min(w=>w.Remaining);
    // Cursor's card represents Cursor models, not the minimum of unrelated model pools.
    // Keep all windows and the actual limiting allowance for history/alerts/details.
    public QuotaWindow? DashboardWindow(string provider)=>provider=="cursor"?Windows.FirstOrDefault(w=>w.Id=="autoPercentUsed"):Windows.OrderBy(w=>w.Remaining).FirstOrDefault();
    public double? DashboardRemaining(string provider)=>DashboardWindow(provider)?.Remaining;
    public static QuotaSnapshot Read(JsonElement data,DateTimeOffset now)
    {
        string Text(string key,string fallback="")=>data.ValueKind==JsonValueKind.Object&&data.TryGetProperty(key,out var field)&&field.ValueKind==JsonValueKind.String?field.GetString()??fallback:fallback;
        DateTimeOffset? captured=null;var windows=new List<QuotaWindow>();bool malformed=false;
        if(data.ValueKind==JsonValueKind.Object&&data.TryGetProperty("at",out var at)&&Timestamp(at) is DateTimeOffset stamp&&stamp<=now)captured=stamp;
        if(captured.HasValue&&data.TryGetProperty("windows",out var list)&&list.ValueKind==JsonValueKind.Array&&list.GetArrayLength()<=32){
            foreach(var item in list.EnumerateArray().Take(32)){
                if(item.ValueKind!=JsonValueKind.Object||!item.TryGetProperty("remaining",out var raw)||!raw.TryGetDoubleSafe(out double remaining)||remaining<0||remaining>100){malformed=true;break;}
                if(!item.TryGetProperty("label",out var label)||label.ValueKind!=JsonValueKind.String){malformed=true;break;}
                DateTimeOffset? reset=null;
                if(item.TryGetProperty("reset",out var rawReset)&&rawReset.ValueKind!=JsonValueKind.Null){reset=Timestamp(rawReset);if(!reset.HasValue){malformed=true;break;}if(reset<=now)continue;}
                string name=label.GetString()??"Quota";if(name.Length>120||name.Any(char.IsControl)){malformed=true;break;}
                string id=item.TryGetProperty("id",out var identifier)&&identifier.ValueKind==JsonValueKind.String?identifier.GetString()??name:name;
                if(id.Length==0||id.Length>160||id.Any(char.IsControl)||windows.Any(w=>w.Id==id)){malformed=true;break;}
                bool rolling=item.TryGetProperty("rolling",out var roll)&&roll.ValueKind==JsonValueKind.True;
                windows.Add(new(name,remaining,reset,id,rolling));
            }
        }
        if(malformed)windows.Clear();
        string scope=Text("scope");if(scope.Length!=64||!scope.All(Uri.IsHexDigit))scope="";
        string state=Text("status","Unavailable");if(captured is DateTimeOffset capture&&now-capture>TimeSpan.FromMinutes(10)&&state is "Live" or "Recent" or "CLI" or "Browser" or "Feed")state="Stale";
        return new(state,Text("source"),Text("detail",state=="Connect"?"Click to set up this connection. No manual numbers needed.":"Connect this source to see its allowance."),captured,windows,scope);
    }
    static DateTimeOffset? Timestamp(JsonElement value)
    {
        if(!value.TryGetDoubleSafe(out double seconds)||seconds<=0||seconds>253402300799)return null;
        return DateTimeOffset.FromUnixTimeSeconds((long)seconds);
    }
    public string ResetSummary(DateTimeOffset now,string provider="")
    {
        var limiting=DashboardWindow(provider);
        if(limiting?.Reset is not DateTimeOffset reset)return "";
        var span=reset-now;
        return span.TotalDays>=1?L.F("Resets in {0}d",Math.Ceiling(span.TotalDays)):span.TotalHours>=1?L.F("Resets in {0}h",Math.Ceiling(span.TotalHours)):L.F("Resets in {0}m",Math.Max(1,Math.Ceiling(span.TotalMinutes)));
    }
}
static class JsonNumbers
{
    public static bool TryGetDoubleSafe(this JsonElement value,out double number){number=0;return value.ValueKind==JsonValueKind.Number&&value.TryGetDouble(out number)&&double.IsFinite(number);}
}
