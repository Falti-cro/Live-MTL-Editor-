using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Input;
using Microsoft.Win32;
using LiveMtlEditor.Models;
using LiveMtlEditor.Services;

namespace LiveMtlEditor.ViewModels;

public sealed class MainViewModel : INotifyPropertyChanged
{
    private string? _objPath;
    private string? _mtlPath;
    private MtlMaterial? _selectedMaterial;
    private bool _isDirty;

    public ObservableCollection<MtlMaterial> Materials { get; } = [];
    public event PropertyChangedEventHandler? PropertyChanged;
    public event Action<MtlMaterial?>? PreviewChanged;

    public string ModelName => _objPath is null ? "No model loaded" : Path.GetFileName(_objPath);
    public string MaterialFileName => _mtlPath is null ? "No MTL loaded" : Path.GetFileName(_mtlPath);
    public string Status => _isDirty ? "Modified • not saved" : "Ready";
    public bool HasMaterials => Materials.Count > 0;
    public MtlMaterial? SelectedMaterial
    {
        get => _selectedMaterial;
        set
        {
            _selectedMaterial = value;
            OnPropertyChanged();
            PreviewChanged?.Invoke(value);
        }
    }

    public ICommand OpenModelCommand { get; }
    public ICommand OpenMtlCommand { get; }
    public ICommand SaveCommand { get; }
    public ICommand AddMaterialCommand { get; }
    public ICommand DeleteMaterialCommand { get; }

    public MainViewModel()
    {
        OpenModelCommand = new RelayCommand(OpenModel);
        OpenMtlCommand = new RelayCommand(OpenMtl);
        SaveCommand = new RelayCommand(Save, () => _mtlPath is not null && _isDirty);
        AddMaterialCommand = new RelayCommand(AddMaterial);
        DeleteMaterialCommand = new RelayCommand(DeleteMaterial, () => SelectedMaterial is not null);
    }

    private void OpenModel()
    {
        var dialog = new Microsoft.Win32.OpenFileDialog { Filter = "Wavefront OBJ (*.obj)|*.obj", Title = "Open 3D model" };
        if (dialog.ShowDialog() != true) return;
        _objPath = dialog.FileName;
        OnPropertyChanged(nameof(ModelName));
        var mtl = FindMtlReference(_objPath);
        if (!string.IsNullOrWhiteSpace(mtl) && File.Exists(mtl)) LoadMtl(mtl);
        ModelOpened?.Invoke(_objPath);
    }

    public event Action<string>? ModelOpened;

    private static string? FindMtlReference(string objPath)
    {
        foreach (var line in File.ReadLines(objPath))
        {
            var trimmed = line.Trim();
            if (trimmed.StartsWith("mtllib ", StringComparison.OrdinalIgnoreCase))
            {
                var name = trimmed[7..].Trim().Trim('"');
                return Path.GetFullPath(Path.Combine(Path.GetDirectoryName(objPath)!, name));
            }
        }
        return null;
    }

    private void OpenMtl()
    {
        var dialog = new Microsoft.Win32.OpenFileDialog { Filter = "Material Library (*.mtl)|*.mtl", Title = "Open material library" };
        if (dialog.ShowDialog() == true) LoadMtl(dialog.FileName);
    }

    private void LoadMtl(string path)
    {
        try
        {
            var parsed = MtlParser.Parse(File.ReadAllText(path));
            Materials.Clear();
            foreach (var material in parsed) Materials.Add(material);
            _mtlPath = path;
            SelectedMaterial = Materials.FirstOrDefault();
            _isDirty = false;
            NotifyState();
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show($"Could not read the MTL file.\n\n{ex.Message}", "Live MTL Editor", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void Save()
    {
        if (_mtlPath is null) return;
        try
        {
            File.WriteAllText(_mtlPath, string.Join(Environment.NewLine + Environment.NewLine, Materials.Select(x => x.ToMtl())) + Environment.NewLine);
            _isDirty = false;
            NotifyState();
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show($"Could not save the MTL file.\n\n{ex.Message}", "Live MTL Editor", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void AddMaterial()
    {
        var material = new MtlMaterial { Name = $"Material_{Materials.Count + 1}" };
        Materials.Add(material);
        SelectedMaterial = material;
        MarkDirty();
    }

    private void DeleteMaterial()
    {
        if (SelectedMaterial is null) return;
        var index = Materials.IndexOf(SelectedMaterial);
        Materials.Remove(SelectedMaterial);
        SelectedMaterial = Materials.Count == 0 ? null : Materials[Math.Clamp(index, 0, Materials.Count - 1)];
        MarkDirty();
    }

    public void MaterialEdited()
    {
        MarkDirty();
        PreviewChanged?.Invoke(SelectedMaterial);
    }

    private void MarkDirty()
    {
        _isDirty = true;
        NotifyState();
        (SaveCommand as RelayCommand)?.Refresh();
    }

    private void NotifyState()
    {
        OnPropertyChanged(nameof(MaterialFileName));
        OnPropertyChanged(nameof(Status));
        OnPropertyChanged(nameof(HasMaterials));
    }

    private void OnPropertyChanged([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
