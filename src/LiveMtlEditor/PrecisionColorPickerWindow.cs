using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace LiveMtlEditor;

public sealed class PrecisionColorPickerWindow : Window
{
    private readonly TextBox hex = new();
    private readonly TextBox[] rgb = { new(), new(), new() };
    private readonly TextBox[] hsv = { new(), new(), new() };
    private readonly Border svField = new() { Height = 190, BorderBrush = Brushes.Gray, BorderThickness = new Thickness(1), Cursor = Cursors.Cross };
    private readonly Slider hue = new() { Minimum = 0, Maximum = 359, Orientation = Orientation.Vertical, Width = 24, Height = 190 };
    private readonly Border oldSwatch = new() { Height = 34, BorderBrush = Brushes.Gray, BorderThickness = new Thickness(1) };
    private readonly Border newSwatch = new() { Height = 34, BorderBrush = Brushes.Gray, BorderThickness = new Thickness(1) };
    private readonly TextBlock hueValue = new();
    private bool syncing, dragging;
    private double h, s, v;
    private Color original;
    public double[] SelectedRgb { get; private set; }

    public PrecisionColorPickerWindow(double[] initial)
    {
        Title = "Precision Color Picker"; Width = 650; Height = 650; MinWidth = 620; MinHeight = 620;
        WindowStartupLocation = WindowStartupLocation.CenterOwner; ResizeMode = ResizeMode.CanResize;
        Background = new SolidColorBrush(Color.FromRgb(32, 36, 43)); Foreground = Brushes.White;
        SelectedRgb = initial.Take(3).Select(x => Math.Clamp(x, 0, 1)).ToArray(); original = ToColor(SelectedRgb);
        var root = new Grid { Margin = new Thickness(20) };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var previews = new Grid { Margin = new Thickness(0, 0, 0, 16) }; previews.ColumnDefinitions.Add(new ColumnDefinition()); previews.ColumnDefinitions.Add(new ColumnDefinition());
        previews.Children.Add(LabeledSwatch("BEFORE", oldSwatch)); var after = LabeledSwatch("CURRENT", newSwatch); Grid.SetColumn(after, 1); previews.Children.Add(after); root.Children.Add(previews);
        var body = new Grid(); body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(46) }); body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(220) }); Grid.SetRow(body, 1); root.Children.Add(body);
        var field = new Grid { Margin = new Thickness(0,0,12,0) };
        field.Children.Add(new Border { Background = new SolidColorBrush(Colors.Red) });
        field.Children.Add(new Rectangle { Fill = new LinearGradientBrush(Colors.White, Colors.Transparent, 0) });
        field.Children.Add(new Rectangle { Fill = new LinearGradientBrush(Color.FromArgb(0,0,0,0), Colors.Black, 90) });
        field.Children.Add(svField); body.Children.Add(field);
        var huePanel = new StackPanel { Margin = new Thickness(0,0,12,0), HorizontalAlignment = HorizontalAlignment.Center };
        hue.Background = new LinearGradientBrush(new GradientStopCollection { new(Colors.Red,0), new(Colors.Yellow,0.167), new(Colors.Lime,0.333), new(Colors.Cyan,0.5), new(Colors.Blue,0.667), new(Colors.Magenta,0.833), new(Colors.Red,1) }, 90);
        huePanel.Children.Add(hue); huePanel.Children.Add(hueValue); Grid.SetColumn(huePanel,1); body.Children.Add(huePanel);
        var values = new StackPanel(); Grid.SetColumn(values,2); body.Children.Add(values);
        values.Children.Add(Label("HEX")); hex.Padding = new Thickness(8); values.Children.Add(hex);
        values.Children.Add(Label("RGB · 0–255")); values.Children.Add(FieldRow(rgb, new[]{"R","G","B"}));
        values.Children.Add(Label("HSV · H 0–359°, S/V 0–100%")); values.Children.Add(FieldRow(hsv, new[]{"H","S","V"}));
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0,20,0,0) };
        var apply = new Button { Content = "Apply", Width = 100, Padding = new Thickness(10), IsDefault = true, Margin = new Thickness(0,0,10,0) };
        var cancel = new Button { Content = "Cancel", Width = 100, Padding = new Thickness(10), IsCancel = true };
        apply.Click += (_,_) => { if (TryReadHex(out var c)) { SetColor(c); DialogResult = true; } else MessageBox.Show(this,"Enter a valid HEX color.","Invalid color",MessageBoxButton.OK,MessageBoxImage.Warning); };
        buttons.Children.Add(apply); buttons.Children.Add(cancel); Grid.SetRow(buttons,2); root.Children.Add(buttons); Content = root;
        svField.Background = Brushes.Transparent;
        svField.PreviewMouseLeftButtonDown += (_,e) => { dragging=true; UpdateFromPoint(e.GetPosition(svField)); svField.CaptureMouse(); };
        svField.PreviewMouseMove += (_,e) => { if(dragging && e.LeftButton==MouseButtonState.Pressed) UpdateFromPoint(e.GetPosition(svField)); };
        svField.PreviewMouseLeftButtonUp += (_,_) => { dragging=false; svField.ReleaseMouseCapture(); };
        hue.ValueChanged += (_,_) => { if(!syncing) { h=hue.Value; UpdateHueField(); SetFromHsv(); } };
        hex.TextChanged += (_,_) => { if(!syncing && TryReadHex(out var c)) SetColor(c); };
        foreach(var t in rgb) t.TextChanged += (_,_) => { if(!syncing && TryReadRgb(out var c)) SetColor(c); };
        foreach(var t in hsv) t.TextChanged += (_,_) => { if(!syncing && TryReadHsv(out var c)) SetColor(c); };
        SetColor(original);
    }
    private static StackPanel LabeledSwatch(string title, Border swatch) { var p=new StackPanel { Margin=new Thickness(0,0,12,0) }; p.Children.Add(Label(title)); p.Children.Add(swatch); return p; }
    private static TextBlock Label(string s) => new() { Text=s, FontWeight=FontWeights.SemiBold, Margin=new Thickness(0,10,0,5), Foreground=Brushes.Gainsboro };
    private static StackPanel FieldRow(TextBox[] f,string[] names) { var p=new StackPanel { Orientation=Orientation.Horizontal }; for(int i=0;i<3;i++){ var c=new StackPanel { Margin=new Thickness(0,0,7,0) }; c.Children.Add(new TextBlock { Text=names[i], Foreground=Brushes.Silver }); f[i].Width=62; f[i].Padding=new Thickness(6); c.Children.Add(f[i]); p.Children.Add(c); } return p; }
    private void UpdateFromPoint(Point p) { if(svField.ActualWidth<=0||svField.ActualHeight<=0)return; s=Math.Clamp(p.X/svField.ActualWidth,0,1); v=1-Math.Clamp(p.Y/svField.ActualHeight,0,1); SetFromHsv(); }
    private void UpdateHueField() { var c=FromHsv(h,1,1); if (((Grid)svField.Parent).Children[0] is Border b) b.Background=new SolidColorBrush(c); }
    private void SetFromHsv() => SetColor(FromHsv(h,s,v));
    private void SetColor(Color c) { syncing=true; SelectedRgb=new[]{c.R/255d,c.G/255d,c.B/255d}; var hsvv=ToHsv(c); h=hsvv.h; s=hsvv.s; v=hsvv.v; hue.Value=h; hueValue.Text=$"{h:0}°"; hex.Text=$"#{c.R:X2}{c.G:X2}{c.B:X2}"; rgb[0].Text=c.R.ToString();rgb[1].Text=c.G.ToString();rgb[2].Text=c.B.ToString();hsv[0].Text=h.ToString("0",CultureInfo.InvariantCulture);hsv[1].Text=(s*100).ToString("0.##",CultureInfo.InvariantCulture);hsv[2].Text=(v*100).ToString("0.##",CultureInfo.InvariantCulture);newSwatch.Background=new SolidColorBrush(c); UpdateHueField(); syncing=false; }
    private bool TryReadHex(out Color c) { var t=hex.Text.Trim().TrimStart('#'); if(t.Length==3)t=string.Concat(t.Select(x=>new string(x,2))); if(t.Length==6&&uint.TryParse(t,NumberStyles.HexNumber,CultureInfo.InvariantCulture,out var n)){c=Color.FromRgb((byte)(n>>16),(byte)(n>>8),(byte)n);return true;} c=Colors.White;return false; }
    private bool TryReadRgb(out Color c) { c=Colors.White; if(!rgb.All(x=>byte.TryParse(x.Text,out _)))return false;c=Color.FromRgb(byte.Parse(rgb[0].Text),byte.Parse(rgb[1].Text),byte.Parse(rgb[2].Text));return true; }
    private bool TryReadHsv(out Color c) { c=Colors.White;if(!double.TryParse(hsv[0].Text,out var hh)||!double.TryParse(hsv[1].Text,out var ss)||!double.TryParse(hsv[2].Text,out var vv)||hh<0||hh>359||ss<0||ss>100||vv<0||vv>100)return false;c=FromHsv(hh,ss/100,vv/100);return true; }
    private static Color ToColor(double[] c)=>Color.FromRgb((byte)Math.Round(c[0]*255),(byte)Math.Round(c[1]*255),(byte)Math.Round(c[2]*255));
    private static (double h,double s,double v) ToHsv(Color c) { double r=c.R/255d,g=c.G/255d,b=c.B/255d,max=Math.Max(r,Math.Max(g,b)),min=Math.Min(r,Math.Min(g,b)),d=max-min,hh=0;if(d>0){if(max==r)hh=60*((g-b)/d%6);else if(max==g)hh=60*((b-r)/d+2);else hh=60*((r-g)/d+4);}if(hh<0)hh+=360;return(hh,max==0?0:d/max,max); }
    private static Color FromHsv(double h,double s,double v) { double c=v*s,x=c*(1-Math.Abs(h/60%2-1)),m=v-c;var q=h switch{<60=>(c,x,0d),<120=>(x,c,0d),<180=>(0d,c,x),<240=>(0d,x,c),<300=>(x,0d,c),_=>(c,0d,x)};return Color.FromRgb((byte)Math.Round((q.Item1+m)*255),(byte)Math.Round((q.Item2+m)*255),(byte)Math.Round((q.Item3+m)*255)); }
}