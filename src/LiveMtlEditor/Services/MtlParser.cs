using System.Globalization;
using LiveMtlEditor.Models;

namespace LiveMtlEditor.Services;

public static class MtlParser
{
    public static List<MtlMaterial> Parse(string text)
    {
        var materials = new List<MtlMaterial>();
        MtlMaterial? current = null;

        foreach (var raw in text.Replace("\r", "").Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith('#')) continue;
            var split = line.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
            var key = split[0];
            var value = split.Length > 1 ? split[1].Trim() : "";

            if (key.Equals("newmtl", StringComparison.OrdinalIgnoreCase))
            {
                current = new MtlMaterial { Name = value };
                materials.Add(current);
                continue;
            }
            if (current is null) continue;

            double Num(string s, double fallback = 0) =>
                double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var n) ? n : fallback;
            double[] Vec(double[] fallback)
            {
                var parts = value.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length < 3) return fallback;
                return [Num(parts[0]), Num(parts[1]), Num(parts[2])];
            }

            switch (key.ToLowerInvariant())
            {
                case "ka": current.Ka = Vec(current.Ka); break;
                case "kd": current.Kd = Vec(current.Kd); break;
                case "ks": current.Ks = Vec(current.Ks); break;
                case "ke": current.Ke = Vec(current.Ke); break;
                case "ns": current.Ns = Num(value, current.Ns); break;
                case "d": current.Opacity = Num(value, current.Opacity); break;
                case "tr": current.Opacity = 1.0 - Num(value); break;
                case "illum": current.Illum = (int)Num(value, current.Illum); break;
                case "pr": current.Roughness = Num(value, current.Roughness); break;
                case "pm": current.Metallic = Num(value, current.Metallic); break;
                case "map_kd": current.DiffuseMap = value; break;
                case "norm": current.NormalMap = value; break;
                case "bump":
                case "map_bump": current.BumpMap = value; break;
                default: current.UnknownLines.Add(raw); break;
            }
        }
        return materials;
    }
}
