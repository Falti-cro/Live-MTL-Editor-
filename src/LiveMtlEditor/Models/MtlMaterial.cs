using System.Globalization;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Media;

namespace LiveMtlEditor.Models;

public sealed class MtlMaterial : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;
    private double[] _kd = [0.8, 0.8, 0.8];
    private void OnPropertyChanged([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    public string Name { get; set; } = "Material";
    public double[] Ka { get; set; } = [0.2, 0.2, 0.2];
    public double[] Kd
    {
        get => _kd;
        set { _kd = value; OnPropertyChanged(); OnPropertyChanged(nameof(KdBrush)); }
    }
    public Brush KdBrush => new SolidColorBrush(Color.FromRgb(
        (byte)Math.Round(Math.Clamp(Kd[0], 0, 1) * 255),
        (byte)Math.Round(Math.Clamp(Kd[1], 0, 1) * 255),
        (byte)Math.Round(Math.Clamp(Kd[2], 0, 1) * 255)));
    public double[] Ks { get; set; } = [0.04, 0.04, 0.04];
    public double[] Ke { get; set; } = [0, 0, 0];
    public double Ns { get; set; } = 32;
    public double Opacity { get; set; } = 1;
    public int Illum { get; set; } = 2;
    public double Roughness { get; set; } = 0.7;
    public double Metallic { get; set; } = 0;
    public string? DiffuseMap { get; set; }
    public string? NormalMap { get; set; }
    public string? BumpMap { get; set; }
    public List<string> UnknownLines { get; } = [];

    public MtlMaterial Clone()
    {
        var clone = new MtlMaterial
        {
            Name = Name, Ka = [.. Ka], Kd = [.. Kd], Ks = [.. Ks], Ke = [.. Ke],
            Ns = Ns, Opacity = Opacity, Illum = Illum, Roughness = Roughness,
            Metallic = Metallic, DiffuseMap = DiffuseMap, NormalMap = NormalMap,
            BumpMap = BumpMap
        };
        clone.UnknownLines.AddRange(UnknownLines);
        return clone;
    }

    public string ToMtl()
    {
        static string V(double[] v) => string.Join(" ", v.Select(x => x.ToString("0.#####", CultureInfo.InvariantCulture)));
        var lines = new List<string>
        {
            $"newmtl {Name}",
            $"Ka {V(Ka)}",
            $"Kd {V(Kd)}",
            $"Ks {V(Ks)}",
            $"Ke {V(Ke)}",
            $"Ns {Ns.ToString("0.#####", CultureInfo.InvariantCulture)}",
            $"d {Opacity.ToString("0.#####", CultureInfo.InvariantCulture)}",
            $"illum {Illum}",
            $"Pr {Roughness.ToString("0.#####", CultureInfo.InvariantCulture)}",
            $"Pm {Metallic.ToString("0.#####", CultureInfo.InvariantCulture)}"
        };
        if (!string.IsNullOrWhiteSpace(DiffuseMap)) lines.Add($"map_Kd {DiffuseMap}");
        if (!string.IsNullOrWhiteSpace(NormalMap)) lines.Add($"norm {NormalMap}");
        if (!string.IsNullOrWhiteSpace(BumpMap)) lines.Add($"bump {BumpMap}");
        lines.AddRange(UnknownLines);
        return string.Join(Environment.NewLine, lines);
    }
}
