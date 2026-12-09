using System.Globalization;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using LiveMtlEditor.Models;
using LiveMtlEditor.ViewModels;

namespace LiveMtlEditor;

public partial class MainWindow : Window
{
    private readonly MainViewModel _vm = new();
    private bool _loadingProperties;

    public MainWindow()
    {
        InitializeComponent();
        DataContext = _vm;
        _vm.ModelOpened += LoadModelInPreview;
        _vm.PreviewChanged += MaterialSelectionChanged;
        Loaded += async (_, _) =>
        {
            await Preview.EnsureCoreWebView2Async();
            Preview.Source = new Uri(System.IO.Path.Combine(AppContext.BaseDirectory, "wwwroot", "index.html"));
        };

        KdR.TextChanged += PropertyChanged;
        KdG.TextChanged += PropertyChanged;
        KdB.TextChanged += PropertyChanged;
        KsR.TextChanged += PropertyChanged;
        KsG.TextChanged += PropertyChanged;
        KsB.TextChanged += PropertyChanged;
        DiffuseMap.TextChanged += PropertyChanged;
        NormalMap.TextChanged += PropertyChanged;
        BumpMap.TextChanged += PropertyChanged;
        foreach (var slider in new[] { Roughness, Metallic, Shininess, OpacitySlider })
            slider.ValueChanged += (_, _) =>
            {
                UpdateSliderLabels();
                PropertyChanged(this, null);
            };
    }

    private void MaterialSelectionChanged(MtlMaterial? material)
    {
        if (material is null) return;
        _loadingProperties = true;
        KdR.Text = F(material.Kd[0]); KdG.Text = F(material.Kd[1]); KdB.Text = F(material.Kd[2]);
        KsR.Text = F(material.Ks[0]); KsG.Text = F(material.Ks[1]); KsB.Text = F(material.Ks[2]);
        Roughness.Value = Math.Clamp(material.Roughness, 0, 1);
        Metallic.Value = Math.Clamp(material.Metallic, 0, 1);
        Shininess.Value = Math.Clamp(material.Ns, 0, 1000);
        OpacitySlider.Value = Math.Clamp(material.Opacity, 0, 1);
        DiffuseMap.Text = material.DiffuseMap ?? "";
        NormalMap.Text = material.NormalMap ?? "";
        BumpMap.Text = material.BumpMap ?? "";
        UpdateSliderLabels();
        _loadingProperties = false;
        _ = SendPreviewMaterial(material);
    }

    private static string F(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);

    private void UpdateSliderLabels()
    {
        RoughnessValue.Text = F(Roughness.Value);
        MetallicValue.Text = F(Metallic.Value);
        ShininessValue.Text = F(Shininess.Value);
        OpacityValue.Text = F(OpacitySlider.Value);
    }

    private void PropertyChanged(object? sender, TextChangedEventArgs? e)
    {
        if (_loadingProperties || _vm.SelectedMaterial is not { } m) return;
        m.Kd = [N(KdR.Text, m.Kd[0]), N(KdG.Text, m.Kd[1]), N(KdB.Text, m.Kd[2])];
        m.Ks = [N(KsR.Text, m.Ks[0]), N(KsG.Text, m.Ks[1]), N(KsB.Text, m.Ks[2])];
        m.Roughness = Roughness.Value;
        m.Metallic = Metallic.Value;
        m.Ns = Shininess.Value;
        m.Opacity = OpacitySlider.Value;
        m.DiffuseMap = EmptyToNull(DiffuseMap.Text);
        m.NormalMap = EmptyToNull(NormalMap.Text);
        m.BumpMap = EmptyToNull(BumpMap.Text);
        _vm.MaterialEdited();
    }

    private static double N(string text, double fallback) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var n) ? Math.Clamp(n, 0, 1) : fallback;
    private static string? EmptyToNull(string s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    private void LoadModelInPreview(string path)
    {
        var safe = JsonSerializer.Serialize(path);
        _ = Preview.CoreWebView2?.ExecuteScriptAsync($"window.loadObj({safe});");
    }

    private async Task SendPreviewMaterial(MtlMaterial m)
    {
        if (Preview.CoreWebView2 is null) return;
        var json = JsonSerializer.Serialize(new
        {
            name = m.Name,
            diffuse = m.Kd,
            specular = m.Ks,
            roughness = m.Roughness,
            metalness = m.Metallic,
            opacity = m.Opacity,
            diffuseMap = m.DiffuseMap,
            normalMap = m.NormalMap,
            bumpMap = m.BumpMap
        });
        await Preview.CoreWebView2.ExecuteScriptAsync($"window.updateMaterial({json});");
    }
}
