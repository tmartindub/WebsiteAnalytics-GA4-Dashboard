using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using WebsiteAnalytics.Models;

namespace WebsiteAnalytics.Views;

public sealed class TrendChart : FrameworkElement
{
    public IReadOnlyList<TrendPoint> Points { get; private set; } = [];
    public void SetPoints(IEnumerable<TrendPoint> points) { Points=points.OrderBy(point=>point.Date).ToArray(); InvalidateVisual(); }
    protected override void OnRender(DrawingContext drawing)
    {
        base.OnRender(drawing);
        if(ActualWidth<100 || ActualHeight<75) return;
        if(Points.Count==0) { DrawText(drawing,App.Translations["Chart.NoReport"],new Point(44,ActualHeight/2),12,(Brush)FindResource("Muted")); return; }
        var left=42d; var top=10d; var width=ActualWidth-left-12; var height=ActualHeight-top-27;
        var tickStep=TickStep(Points.Max(point=>point.Users));
        var max=tickStep*4;
        var gridPen=new Pen((Brush)FindResource("Line"),1);
        for(var tick=0;tick<=4;tick++)
        {
            var y=top+height-height*tick/4;
            drawing.DrawLine(gridPen,new(left,y),new(left+width,y));
            DrawText(drawing,(tickStep*tick).ToString("N0",CultureInfo.GetCultureInfo(App.Translations.ActiveLanguage)),new(0,y-7),10,(Brush)FindResource("Muted"));
        }
        var brush=(Brush)FindResource("Blue");
        var step=width/Points.Count;
        var previous=new Point();
        for(var index=0;index<Points.Count;index++)
        {
            var point=new Point(left+step*(index+.5),top+height-Points[index].Users/max*height);
            if(Points.Count>60)
            { if(index>0) drawing.DrawLine(new Pen(brush,1.8),previous,point); }
            else if(Points[index].Users>0) drawing.DrawRoundedRectangle(brush,null,new Rect(point.X-Math.Min(30,step*.6)/2,point.Y,Math.Min(30,step*.6),Math.Max(0,top+height-point.Y)),2,2);
            previous=point;
            if(index==0 || index==Points.Count-1 || (index%Math.Max(1,(int)Math.Ceiling(Points.Count/5d))==0 && (Points.Count-1-index)*step>=80))
                DrawText(drawing,Points[index].Date.ToString("MMM d",CultureInfo.GetCultureInfo(App.Translations.ActiveLanguage)),new(Math.Clamp(point.X-12,left,ActualWidth-50),top+height+7),10,(Brush)FindResource("Muted"));
        }
    }
    public static double TickStep(double maximum) => Math.Max(1,Math.Ceiling(maximum/4));
    protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo) { base.OnRenderSizeChanged(sizeInfo); InvalidateVisual(); }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if(Points.Count==0 || ActualWidth<=54) return;
        var index=Math.Clamp((int)((e.GetPosition(this).X-42)/(ActualWidth-54)*Points.Count),0,Points.Count-1);
        ToolTip=App.Translations.Format("Chart.Tooltip",Points[index].Date,Points[index].Users);
    }
    private void DrawText(DrawingContext drawing,string text,Point origin,double size,Brush brush) => drawing.DrawText(new FormattedText(text,CultureInfo.GetCultureInfo(App.Translations.ActiveLanguage),FlowDirection.LeftToRight,new Typeface("Segoe UI"),App.Translations.ActiveLanguage=="ar"?size+1:size,brush,VisualTreeHelper.GetDpi(this).PixelsPerDip),origin);
}
