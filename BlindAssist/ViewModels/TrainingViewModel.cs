using System.Collections.ObjectModel;
using System.Windows.Input;
using BlindAssist.Models;
using BlindAssist.Services;

namespace BlindAssist.ViewModels;

public class TrainingViewModel : ViewModelBase
{
    private readonly TrainingService _trainingService;
    private readonly TTSService _ttsService;

    private string _newObjectName = string.Empty;
    private string _newObjectChineseName = string.Empty;
    private bool _isTraining;
    private string _statusText = "就绪";
    private CustomObject? _selectedObject;

    public string NewObjectName
    {
        get => _newObjectName;
        set => SetProperty(ref _newObjectName, value);
    }

    public string NewObjectChineseName
    {
        get => _newObjectChineseName;
        set => SetProperty(ref _newObjectChineseName, value);
    }

    public bool IsTraining
    {
        get => _isTraining;
        set => SetProperty(ref _isTraining, value);
    }

    public string StatusText
    {
        get => _statusText;
        set => SetProperty(ref _statusText, value);
    }

    public CustomObject? SelectedObject
    {
        get => _selectedObject;
        set
        {
            if (SetProperty(ref _selectedObject, value))
                _ = UpdateSampleCount();
        }
    }

    private int _selectedObjectSampleCount;
    public int SelectedObjectSampleCount
    {
        get => _selectedObjectSampleCount;
        set => SetProperty(ref _selectedObjectSampleCount, value);
    }

    public ObservableCollection<CustomObject> CustomObjects { get; } = new();

    public ICommand AddObjectCommand { get; }
    public ICommand DeleteObjectCommand { get; }
    public ICommand TrainCommand { get; }

    public TrainingViewModel(TrainingService trainingService, TTSService ttsService)
    {
        _trainingService = trainingService;
        _ttsService = ttsService;

        AddObjectCommand = new RelayCommand(async () => await AddObject(),
            () => !string.IsNullOrWhiteSpace(NewObjectName) && !string.IsNullOrWhiteSpace(NewObjectChineseName));
        DeleteObjectCommand = new RelayCommand(async () => await DeleteObject(),
            () => SelectedObject != null);
        TrainCommand = new RelayCommand(async () => await Train(), () => !IsTraining);

        _ = LoadObjectsAsync();
    }

    private async Task LoadObjectsAsync()
    {
        var objects = await _trainingService.GetAllObjectsAsync();
        CustomObjects.Clear();
        foreach (var obj in objects)
            CustomObjects.Add(obj);
    }

    private async Task AddObject()
    {
        if (string.IsNullOrWhiteSpace(NewObjectName) || string.IsNullOrWhiteSpace(NewObjectChineseName))
            return;

        await _trainingService.AddCustomObjectAsync(NewObjectName.Trim(), NewObjectChineseName.Trim());
        _ttsService.Speak($"已添加{NewObjectChineseName}");

        NewObjectName = string.Empty;
        NewObjectChineseName = string.Empty;
        await LoadObjectsAsync();
    }

    private async Task DeleteObject()
    {
        if (SelectedObject == null) return;

        var name = SelectedObject.ChineseName;
        await _trainingService.DeleteObjectAsync(SelectedObject.Id);
        _ttsService.Speak($"已删除{name}");
        SelectedObject = null;
        await LoadObjectsAsync();
    }

    private async Task Train()
    {
        IsTraining = true;
        StatusText = "正在训练...";
        _ttsService.Speak("开始训练");

        try
        {
            await _trainingService.RetrainAsync();
            StatusText = "训练完成";
            _ttsService.Speak("训练完成");
        }
        catch (Exception ex)
        {
            StatusText = $"训练失败: {ex.Message}";
            _ttsService.Speak("训练失败");
        }
        finally
        {
            IsTraining = false;
        }
    }

    private async Task UpdateSampleCount()
    {
        if (SelectedObject != null)
        {
            SelectedObjectSampleCount = await _trainingService.GetSampleCountAsync(SelectedObject.Id);
        }
        else
        {
            SelectedObjectSampleCount = 0;
        }
    }
}
