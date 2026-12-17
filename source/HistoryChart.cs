using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace Prism;

public sealed class HistoryChart : FrameworkElement
{
    UsagePoint[] points=Array.Empty<UsagePoint>();DateTimeOffset start,end,now;long[] resets=Array.Empty<long>();CapacityEstimate? forecast;
    public void Set(UsagePoint[] values,DateTimeOffset start,DateTimeOffset end,long[]? resets=null,CapacityEstimate? forecast=null,DateTimeOffset? now=null){points=values;this.start=start;this.end=end;this.resets=resets??Array.Empty<long>();this.forecast=forecast;this.now=now??DateTimeOffset.UtcNow;InvalidateVisual();}
    protected override void OnRender(DrawingContext drawing)
    {
        base.OnRender(drawing);drawing.DrawRectangle(Brushes.Transparent,null,new Rect(RenderSize));double w=Math.Max(1,ActualWidth-52),h=Math.Max(1,ActualHeight-40),left=38,top=8;
        var muted=Theme.Solid(Color.FromRgb(185,205,225));var line=new Pen(Theme.Solid(Color.FromRgb(68,88,115)),.6);var accent=Theme.Solid(Color.FromRgb(106,245,226));
        FormattedText Format(string value,Brush brush,double size=10)=>new(value,CultureInfo.CurrentCulture,FlowDirection.LeftToRight,new Typeface("Segoe UI"),size,brush,VisualTreeHelper.GetDpi(this).PixelsPerDip);
        void Label(string value,Point location)=>drawing.DrawText(Format(value,muted),location);
        foreach(int percent in new[]{0,25,50,75,100}){double y=top+h*(1-percent/100d);drawing.DrawLine(line,new(left,y),new(left+w,y));Label(percent.ToString(CultureInfo.CurrentCulture),new(4,y-6));}
        if(end<=start)return;
        // Evenly spaced time ticks; the count follows the available width so labels never overlap.
        var faint=new Pen(Theme.Solid(Color.FromArgb(70,68,88,115)),.6);int ticks=(int)Math.Clamp(Math.Floor(w/150),1,6);
        for(int i=0;i<=ticks;i++){var at=start+TimeSpan.FromSeconds((end-start).TotalSeconds*i/ticks);double x=left+w*i/ticks;var text=Format(at.LocalDateTime.ToString(DateFormat,CultureInfo.CurrentCulture),muted);
            if(i>0&&i<ticks)drawing.DrawLine(faint,new(x,top),new(x,top+h));drawing.DrawText(text,new(Math.Clamp(x-text.Width/2,left,left+w-text.Width),top+h+10));}
        // History older than 48 hours is stored hourly, so allow a wider spacing there before drawing a gap.
        long detailed=now.AddHours(-48).ToUnixTimeSeconds();
        double duration=(end-start).TotalSeconds;var geometry=new StreamGeometry();using(var path=geometry.Open()){
            long prior=0;double previous=0;foreach(var p in points){double x=left+w*(p.At-start.ToUnixTimeSeconds())/duration,y=top+h*(1-p.Remaining/100);
                if(prior==0||p.At-prior>(p.At<detailed?7500:3600)||p.Remaining>previous+.2||resets.Any(r=>r>prior&&r<=p.At))path.BeginFigure(new(x,y),false,false);else path.LineTo(new(x,y),true,false);prior=p.At;previous=p.Remaining;
            }
        }
        drawing.DrawGeometry(null,new Pen(accent,1.8){LineJoin=PenLineJoin.Round},geometry);
        var dashed=new Pen(muted,1){DashStyle=DashStyles.Dash};
        foreach(long reset in resets.Where(r=>r>=start.ToUnixTimeSeconds()&&r<=end.ToUnixTimeSeconds())){double x=left+w*(reset-start.ToUnixTimeSeconds())/duration;drawing.DrawLine(dashed,new(x,top),new(x,top+h));var tag=Format(L.T("Reset"),muted);drawing.DrawText(tag,new(Math.Clamp(x-tag.Width/2,left,left+w-tag.Width),top-2));}
        Point Position(UsagePoint p)=>new(left+w*(p.At-start.ToUnixTimeSeconds())/duration,top+h*(1-p.Remaining/100));
        if(forecast?.Reliable==true&&forecast.ProjectedRemaining is double remaining&&points.Length>0&&end>now){
            var from=Position(points[^1]);var to=new Point(left+w,top+h*(1-remaining/100));drawing.DrawLine(dashed,from,to);drawing.DrawEllipse(null,new Pen(muted,1.2),to,3,3);
            // Label the projection at its end, above or below the line depending on room.
            var tag=Format(L.T("Estimate")+" "+remaining.ToString("0",CultureInfo.CurrentCulture)+"%",muted);drawing.DrawText(tag,new(Math.Max(from.X,left+w-tag.Width),to.Y>top+h-18?to.Y-tag.Height-4:to.Y+5));
        }
        foreach(var p in points)drawing.DrawEllipse(accent,null,Position(p),1.6,1.6);
        if(points.Length>0)drawing.DrawEllipse(accent,new Pen(Theme.Solid(Color.FromArgb(90,106,245,226)),4),Position(points[^1]),3,3);
        if(hovered>=0&&hovered<points.Length){var at=Position(points[hovered]);drawing.DrawLine(faint,new(at.X,top),new(at.X,top+h));drawing.DrawEllipse(Theme.Solid(Color.FromRgb(248,251,255)),new Pen(accent,2),at,4,4);}
        if(hovered<0)ToolTip=L.T("Remaining allowance (%)")+" · "+points.Length.ToString(CultureInfo.CurrentCulture);
        System.Windows.Automation.AutomationProperties.SetName(this,L.T("Remaining allowance (%)")+" · "+points.Length);
    }
    public bool Use24Hour {get;set;}=true;
    string DateFormat=>Use24Hour?"MMM d HH:mm":"MMM d h:mm tt";
    int hovered=-1;
    // Hovering shows the nearest sample's time and value instead of only a sample count.
    protected override void OnMouseMove(System.Windows.Input.MouseEventArgs e)
    {
        base.OnMouseMove(e);if(points.Length==0||end<=start)return;
        double w=Math.Max(1,ActualWidth-52),left=38,x=e.GetPosition(this).X,duration=(end-start).TotalSeconds;
        long at=start.ToUnixTimeSeconds()+(long)((x-left)/w*duration);
        int index=0;long best=long.MaxValue;for(int i=0;i<points.Length;i++){long distance=Math.Abs(points[i].At-at);if(distance<best){best=distance;index=i;}}
        if(index==hovered)return;hovered=index;var p=points[index];
        ToolTip=DateTimeOffset.FromUnixTimeSeconds(p.At).LocalDateTime.ToString("ddd "+DateFormat,CultureInfo.CurrentCulture)+" · "+p.Remaining.ToString("0.#",CultureInfo.CurrentCulture)+"%";InvalidateVisual();
    }
    protected override void OnMouseLeave(System.Windows.Input.MouseEventArgs e){base.OnMouseLeave(e);hovered=-1;InvalidateVisual();}
}
