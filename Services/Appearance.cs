using System.Windows;
using System.Windows.Media;

namespace WebsiteAnalytics.Services;

public sealed record AnalyticsPalette(string Name,string Accent,string Canvas,string Ink,string Surface,string CardSurface)
{
    public string AccentInk => Appearance.ContrastInk(Accent);
}

public static class Appearance
{
    public static readonly AnalyticsPalette[] Palettes =
    [
        new("Orange & Blue","#1974DF","#F2F5FA","#17324F","#FFFFFF","#EDF3FA"),
        new("Porcelain Blue","#D87732","#EFF3F6","#173650","#FFFFFF","#E3EDF5"),
        new("Warm Parchment","#D87732","#F4EEDF","#4D3825","#FFFCF6","#EFE3CC"),
        new("Cobalt Harbor","#2E6DD4","#BBD1F3","#183560","#FFFFFF","#E4EDF9"),
        new("Royal Current","#3FA4F4","#223A63","#EEF5F7","#3A5B8A","#34527D"),
        new("Emerald Glass","#13916E","#B6E0D3","#114639","#FAFFFD","#E4F5EE"),
        new("Copper Dawn","#B8582E","#EBCBB8","#60301C","#FFF8F4","#F8E9DF"),
        new("Indigo Velvet","#604EC9","#CDC6F0","#2D2463","#FFFCFF","#EEE9F9"),
        new("Cranberry Silk","#B53666","#EBBFD0","#601F3A","#FFFAFC","#F9E8EF"),
        new("Atlantic Teal","#187696","#B4D7E2","#143F4E","#FAFEFF","#E2F1F6"),
        new("Midnight Copper","#E59A47","#2C2D36","#F5F0EA","#334059","#3D4556"),
        new("Pine Gold","#BC9235","#DEDBBF","#2D482C","#FAFDF8","#F0ECD9"),
        new("Graphite Ice","#5C8EE2","#29374D","#F1F6FA","#3B4A63","#394A61"),
        new("Verdant Slate","#267854","#B8D5C7","#1D3D2F","#F9FDFA","#E5F0E9")
    ];
    public static AnalyticsPalette Current { get; private set; }=Palettes[0];
    public static AnalyticsPalette Resolve(string name) => Palettes.FirstOrDefault(palette=>palette.Name==name)??Palettes[0];
    public static string ContrastInk(string color)
    {
        var rgb=(Color)ColorConverter.ConvertFromString(color);
        double Linear(byte component) {var value=component/255d;return value<=.04045?value/12.92:Math.Pow((value+.055)/1.055,2.4);}
        return .2126*Linear(rgb.R)+.7152*Linear(rgb.G)+.0722*Linear(rgb.B)>.179?"#000000":"#FFFFFF";
    }
    public static void Apply(string name)
    {
        Current=Resolve(name);
        var palette=Current;
        Color Parse(string value) => (Color)ColorConverter.ConvertFromString(value);
        Color Mix(Color first,Color second,double proportion) => Color.FromRgb((byte)(first.R*(1-proportion)+second.R*proportion),(byte)(first.G*(1-proportion)+second.G*proportion),(byte)(first.B*(1-proportion)+second.B*proportion));
        var ink=Parse(palette.Ink); var surface=Parse(palette.Surface); var canvas=Parse(palette.Canvas);
        var colors=new Dictionary<string,Color>
        {
            ["Blue"]=Parse(palette.Accent),["PrimaryText"]=Parse(palette.AccentInk),["Orange"]=Parse(palette.Name=="Orange & Blue"?"#E88824":palette.Accent),
            ["Ink"]=ink,["Navy"]=ink,["Canvas"]=canvas,["Surface"]=surface,["Soft"]=Parse(palette.CardSurface),
            ["Muted"]=Mix(ink,surface,.3),["Line"]=Mix(surface,ink,.2),["Alternate"]=Mix(surface,canvas,.28),
            ["Selection"]=Mix(surface,Parse(palette.Accent),.23),["Header"]=palette.Name=="Orange & Blue"?Parse("#123353"):Mix(canvas,Colors.Black,.65)
        };
        foreach(var pair in colors) Application.Current.Resources[pair.Key]=new SolidColorBrush(pair.Value);
    }
}
