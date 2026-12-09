using System.Globalization;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using Forms = System.Windows.Forms;
using LiveMtlEditor.Models;
using LiveMtlEditor.ViewModels;
using Microsoft.Web.WebView2.Core;

namespace LiveMtlEditor;

public partial class MainWindow : Window
{
    private readonly MainViewModel _vm = new();
    private bool _loadingProperties;
    private string? _pendingModelPath;
    private string? _mappedModelDirectory;

    public MainWindow()
    {
        InitializeComponent();
        DataContext = _vm;
        _vm.ModelOpened += LoadModelInPreview;
        _vm.PreviewChanged += MaterialSelectionChanged;

        Loaded += async (_, _) =>
        {
            await Preview.EnsureCoreWebView2Async();
            var webRoot = System.IO.Path.Combine(AppContext.BaseDirectory, "wwwroot");
            Preview.CoreWebView2.SetVirtualHostNameToFolderMapping(
                "app.local", webRoot, CoreWebView2HostResourceAccessKind.Allow);
            Preview.CoreWebView2.NavigationCompleted += (_, _) =>
            {
                if (!string.IsNullOrWhiteSpace(_pendingModelPath))
                    LoadModelInPreview(_pendingModelPath);
            };
            Preview.Source = new Uri("https://app.local/index.html");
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
        if (Preview.CoreWebView2 is not null)
        {
            var nameJson = JsonSerializer.Serialize(material.Name);
            _ = Preview.CoreWebView2.ExecuteScriptAsync($"window.focusMaterial({nameJson});");
        }
    }

    private void ViewAll_Click(object sender, RoutedEventArgs e)
    {
        _ = Preview.CoreWebView2?.ExecuteScriptAsync("window.viewAllMaterials();");
    }

    private void ChooseKdColor_Click(object sender, RoutedEventArgs e)
    {
        if (_vm.SelectedMaterial is not { } material) return;
        if (ChooseColor(material.Kd, out var rgb))
        {
            _loadingProperties = true;
            material.Kd = rgb;
            KdR.Text = F(rgb[0]); KdG.Text = F(rgb[1]); KdB.Text = F(rgb[2]);
            _loadingProperties = false;
            _vm.MaterialEdited();
        }
    }

    private void ChooseKsColor_Click(object sender, RoutedEventArgs e)
    {
        if (_vm.SelectedMaterial is not { } material) return;
        if (ChooseColor(material.Ks, out var rgb))
        {
            _loadingProperties = true;
            material.Ks = rgb;
            KsR.Text = F(rgb[0]); KsG.Text = F(rgb[1]); KsB.Text = F(rgb[2]);
            _loadingProperties = false;
            _vm.MaterialEdited();
        }
    }

    private static bool ChooseColor(double[] current, out double[] rgb)
    {
        using var dialog = new Forms.ColorDialog
        {
            FullOpen = true,
            AnyColor = true,
            Color = System.Drawing.Color.FromArgb(
                (int)Math.Round(Math.Clamp(current[0], 0, 1) * 255),
                (int)Math.Round(Math.Clamp(current[1], 0, 1) * 255),
                (int)Math.Round(Math.Clamp(current[2], 0, 1) * 255))
        };
        if (dialog.ShowDialog() == Forms.DialogResult.OK)
        {
            rgb = [dialog.Color.R / 255.0, dialog.Color.G / 255.0, dialog.Color.B / 255.0];
            return true;
        }
        rgb = current;
        return false;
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
        _pendingModelPath = path;
        if (Preview.CoreWebView2 is null) return;

        var directory = System.IO.Path.GetDirectoryName(path);
        if (string.IsNullOrWhiteSpace(directory) || !System.IO.Directory.Exists(directory)) return;
        if (!string.Equals(_mappedModelDirectory, directory, StringComparison.OrdinalIgnoreCase))
        {
            try { Preview.CoreWebView2.ClearVirtualHostNameToFolderMapping("model.local"); } catch { }
            Preview.CoreWebView2.SetVirtualHostNameToFolderMapping(
                "model.local", directory, CoreWebView2HostResourceAccessKind.Allow);
            _mappedModelDirectory = directory;
        }

        try
        {
            var objText = System.IO.File.ReadAllText(path);
            var mtlPath = FindMtlPath(objText, directory);
            string? mtlText = null;
            var textureBaseUrl = "https://model.local/";
            if (mtlPath is not null && System.IO.File.Exists(mtlPath))
            {
                mtlText = System.IO.File.ReadAllText(mtlPath);
                var mtlDirectory = System.IO.Path.GetDirectoryName(mtlPath);
                if (!string.IsNullOrWhiteSpace(mtlDirectory) &&
                    !string.Equals(mtlDirectory, directory, StringComparison.OrdinalIgnoreCase))
                {
                    try { Preview.CoreWebView2.ClearVirtualHostNameToFolderMapping("mtl.local"); } catch { }
                    Preview.CoreWebView2.SetVirtualHostNameToFolderMapping(
                        "mtl.local", mtlDirectory, CoreWebView2HostResourceAccessKind.Allow);
                    textureBaseUrl = "https://mtl.local/";
                }
            }

            var payload = JsonSerializer.Serialize(new
            {
                objText,
                mtlText,
                textureBaseUrl,
                fileName = System.IO.Path.GetFileName(path)
            });
            _ = Preview.CoreWebView2.ExecuteScriptAsync($"window.loadObjData({payload});");
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show($"Could not read the OBJ/MTL files.\\n\\n{ex.Message}",
                "Live MTL Editor", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }


    private static string? FindMtlPath(string objText, string objDirectory)
    {
        foreach (var line in objText.Split(new[] { "\\r\\n", "\\n" }, StringSplitOptions.None))
        {
            var trimmed = line.Trim();
            if (!trimmed.StartsWith("mtllib ", StringComparison.OrdinalIgnoreCase)) continue;
            var name = trimmed[7..].Trim().Trim('"');
            if (string.IsNullOrWhiteSpace(name)) return null;
            return System.IO.Path.GetFullPath(System.IO.Path.Combine(objDirectory, name));
        }
        return null;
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
