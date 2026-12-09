using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace LiveMtlEditor;

public sealed class PrecisionColorPickerWindow : Window
{
    private readonly TextBox hex = new();
    private readonly TextBox[] rgb = { new(), new(), new() };
    private readonly TextBox[] hsv = { new(), new(), new() };
    private readonly Slider hue = new() { Minimum=0, Maximum=360 };
    private readonly Slider sat = new() { Minimum=0, Maximum=100 };
    private readonly Slider val = new() { Minimum=0, Maximum=100 };
    private readonly Border preview = new() { Height=58, BorderThickness=new Thickness(1), BorderBrush=Brushes.Gray };
    private bool syncing;
    public double[] SelectedRgb { get; private set; }

    public PrecisionColorPickerWindow(double[] initial)
    {
        Title="Precision Color Picker"; Width=410; Height=550; ResizeMode=ResizeMode.NoResize;
        WindowStartupLocation=WindowStartupLocation.CenterOwner; Background=new SolidColorBrush(Color.FromRgb(35,39,46)); Foreground=Brushes.White;
        SelectedRgb=initial.Take(3).Select(x=>Math.Clamp(x,0,1)).ToArray();
        var root=new StackPanel { Margin=new Thickness(18) };
        root.Children.Add(new TextBlock { Text="COLOR PREVIEW", FontWeight=FontWeights.Bold, Margin=new Thickness(0,0,0,7) }); root.Children.Add(preview);
        root.Children.Add(Label("HEX")); hex.Padding=new Thickness(7); root.Children.Add(hex);
        root.Children.Add(Label("RGB (0–255)")); root.Children.Add(Row(rgb,new[]{"R","G","B"}));
        root.Children.Add(Label("HSV (H 0–360, S/V 0–100)")); root.Children.Add(Row(hsv,new[]{"H","S","V"}));
        AddSlider(root,"Hue",hue); AddSlider(root,"Saturation",sat); AddSlider(root,"Brightness",val);
        var buttons=new StackPanel { Orientation=Orientation.Horizontal, HorizontalAlignment=HorizontalAlignment.Right, Margin=new Thickness(0,16,0,0) };
        var ok=new Button { Content="Apply", Width=90, Padding=new Thickness(8), IsDefault=true, Margin=new Thickness(0,0,8,0) };
        var cancel=new Button { Content="Cancel", Width=90, Padding=new Thickness(8), IsCancel=true };
        ok.Click+=(_,_)=>{ if(TryHex(hex.Text,out var c)){SetColor(c); DialogResult=true;} else MessageBox.Show(this,"Enter a valid HEX color.","Invalid color",MessageBoxButton.OK,MessageBoxImage.Warning); };
        buttons.Children.Add(ok); buttons.Children.Add(cancel); root.Children.Add(buttons); Content=root;
        hex.TextChanged+=(_,_)=>{if(!syncing&&TryHex(hex.Text,out var c))SetColor(c);};
        foreach(var t in rgb)t.TextChanged+=(_,_)=>{if(!syncing&&TryRgb(out var c))SetColor(c);};
        foreach(var t in hsv)t.TextChanged+=(_,_)=>{if(!syncing&&TryHsv(out var c))SetColor(c);};
        hue.ValueChanged+=SliderChanged; sat.ValueChanged+=SliderChanged; val.ValueChanged+=SliderChanged; SetColor(ToColor(SelectedRgb));
    }
    private static TextBlock Label(string s)=>new(){Text=s,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,12,0,3)};
    private static StackPanel Row(TextBox[] fields,string[] names){var p=new StackPanel{Orientation=Orientation.Horizontal};for(int i=0;i<3;i++){p.Children.Add(new TextBlock{Text=names[i],VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,5,0)});fields[i].Width=85;fields[i].Padding=new Thickness(6);fields[i].Margin=new Thickness(0,0,12,0);p.Children.Add(fields[i]);}return p;}
    private static void AddSlider(Panel p,string name,Slider s){p.Children.Add(new TextBlock{Text=name,Margin=new Thickness(0,9,0,0)});p.Children.Add(s);}
    private void SliderChanged(object? sender,RoutedPropertyChangedEventArgs<double> e){if(!syncing)SetColor(FromHsv(hue.Value,sat.Value/100,val.Value/100));}
    private bool TryRgb(out Color c){c=Colors.White;if(rgb.Any(t=>!byte.TryParse(t.Text,out _)))return false;c=Color.FromRgb(byte.Parse(rgb[0].Text),byte.Parse(rgb[1].Text),byte.Parse(rgb[2].Text));return true;}
    private bool TryHsv(out Color c){c=Colors.White;if(!double.TryParse(hsv[0].Text,NumberStyles.Float,CultureInfo.InvariantCulture,out var h)||!double.TryParse(hsv[1].Text,NumberStyles.Float,CultureInfo.InvariantCulture,out var s)||!double.TryParse(hsv[2].Text,NumberStyles.Float,CultureInfo.InvariantCulture,out var v)||h<0||h>360||s<0||s>100||v<0||v>100)return false;c=FromHsv(h,s/100,v/100);return true;}
    private void SetColor(Color c){syncing=true;SelectedRgb=new[]{c.R/255d,c.G/255d,c.B/255d};preview.Background=new SolidColorBrush(c);hex.Text=$"#{c.R:X2}{c.G:X2}{c.B:X2}";rgb[0].Text=c.R.ToString();rgb[1].Text=c.G.ToString();rgb[2].Text=c.B.ToString();var h=ToHsv(c);hue.Value=h.h;sat.Value=h.s*100;val.Value=h.v*100;hsv[0].Text=h.h.ToString("0.##",CultureInfo.InvariantCulture);hsv[1].Text=(h.s*100).ToString("0.##",CultureInfo.InvariantCulture);hsv[2].Text=(h.v*100).ToString("0.##",CultureInfo.InvariantCulture);syncing=false;}
    private static bool TryHex(string s,out Color c){c=Colors.White;s=s.Trim().TrimStart((char)35);if(s.Length==3)s=string.Concat(s.Select(ch=>new string(ch,2)));if(s.Length!=6||!uint.TryParse(s,NumberStyles.HexNumber,CultureInfo.InvariantCulture,out var n))return false;c=Color.FromRgb((byte)(n>>16),(byte)(n>>8),(byte)n);return true;}
    private static Color ToColor(double[] c)=>Color.FromRgb((byte)Math.Round(c[0]*255),(byte)Math.Round(c[1]*255),(byte)Math.Round(c[2]*255));
    private static (double h,double s,double v) ToHsv(Color c){double r=c.R/255d,g=c.G/255d,b=c.B/255d,max=Math.Max(r,Math.Max(g,b)),min=Math.Min(r,Math.Min(g,b)),d=max-min,h=0;if(d>0){if(max==r)h=60*((g-b)/d%6);else if(max==g)h=60*((b-r)/d+2);else h=60*((r-g)/d+4);}if(h<0)h+=360;return(h,max==0?0:d/max,max);}
    private static Color FromHsv(double h,double s,double v){double c=v*s,x=c*(1-Math.Abs(h/60%2-1)),m=v-c;var q=h switch{<60=>(c,x,0d),<120=>(x,c,0d),<180=>(0d,c,x),<240=>(0d,x,c),<300=>(x,0d,c),_=>(c,0d,x)};return Color.FromRgb((byte)Math.Round((q.Item1+m)*255),(byte)Math.Round((q.Item2+m)*255),(byte)Math.Round((q.Item3+m)*255));}
}