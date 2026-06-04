using System.Collections.ObjectModel;
using System.IO;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using BlindAssist.Converters;
using BlindAssist.Models;
using BlindAssist.Services;
using OpenCvSharp;

namespace BlindAssist.ViewModels;

public class AnnotationViewModel : ViewModelBase
{
    private readonly CameraService _cameraService;
    private readonly InferenceService _inferenceService;
    private readonly TrainingService _trainingService;
    private readonly TTSService _ttsService;

    private BitmapSource? _currentImage;
    private Mat? _currentMat;
    private string _statusText = "请加载图片或从相机捕获";
    private CustomObject? _selectedObject;
    private SampleDisplayItem? _selectedSample;
    private bool _isReAnnotating;
    private int _reAnnotatingSampleId;

    public BitmapSource? CurrentImage
    {
        get => _currentImage;
        set => SetProperty(ref _currentImage, value);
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
                _ = LoadSamplesForSelectedObject();
        }
    }

    public SampleDisplayItem? SelectedSample
    {
        get => _selectedSample;
        set => SetProperty(ref _selectedSample, value);
    }

    public bool IsReAnnotating
    {
        get => _isReAnnotating;
        set => SetProperty(ref _isReAnnotating, value);
    }

    public ObservableCollection<CustomObject> AvailableObjects { get; } = new();
    public ObservableCollection<BoundingBox> Annotations { get; } = new();
    public ObservableCollection<SampleDisplayItem> ExistingSamples { get; } = new();

    public ICommand CaptureFromCameraCommand { get; }
    public ICommand LoadFromFileCommand { get; }
    public ICommand ClearAnnotationsCommand { get; }
    public ICommand SubmitCommand { get; }
    public ICommand DeleteSampleCommand { get; }
    public ICommand ReAnnotateSampleCommand { get; }
    public ICommand CancelReAnnotateCommand { get; }

    public AnnotationViewModel(CameraService cameraService, InferenceService inferenceService,
        TrainingService trainingService, TTSService ttsService)
    {
        _cameraService = cameraService;
        _inferenceService = inferenceService;
        _trainingService = trainingService;
        _ttsService = ttsService;

        CaptureFromCameraCommand = new RelayCommand(CaptureFromCamera);
        LoadFromFileCommand = new RelayCommand(LoadFromFile);
        ClearAnnotationsCommand = new RelayCommand(() =>
        {
            Annotations.Clear();
            IsReAnnotating = false;
            _ttsService.Speak("已清除所有标注");
        });
        SubmitCommand = new RelayCommand(async () => await SubmitAnnotations(),
            () => Annotations.Count > 0 && SelectedObject != null);
        DeleteSampleCommand = new RelayCommand(async () => await DeleteSelectedSample(),
            () => SelectedSample != null);
        ReAnnotateSampleCommand = new RelayCommand(async () => await StartReAnnotate(),
            () => SelectedSample != null);
        CancelReAnnotateCommand = new RelayCommand(() =>
        {
            IsReAnnotating = false;
            Annotations.Clear();
            StatusText = "已取消重新标注";
        });

        _ = LoadObjectsAsync();
    }

    private async Task LoadObjectsAsync()
    {
        var objects = await _trainingService.GetAllObjectsAsync();
        AvailableObjects.Clear();
        foreach (var obj in objects)
            AvailableObjects.Add(obj);
    }

    private async Task LoadSamplesForSelectedObject()
    {
        ExistingSamples.Clear();
        if (SelectedObject == null) return;

        var samples = await _trainingService.GetSamplesForObjectAsync(SelectedObject.Id);
        foreach (var sample in samples)
        {
            var displayItem = new SampleDisplayItem
            {
                Id = sample.Id,
                CustomObjectId = sample.CustomObjectId,
                BoundingBoxJson = sample.BoundingBoxJson,
                CreatedAt = sample.CreatedAt,
                Thumbnail = BytesToThumbnail(sample.ImageData)
            };
            ExistingSamples.Add(displayItem);
        }
    }

    private static BitmapSource? BytesToThumbnail(byte[] imageData)
    {
        try
        {
            var bitmap = new BitmapImage();
            using var ms = new MemoryStream(imageData);
            bitmap.BeginInit();
            bitmap.StreamSource = ms;
            bitmap.DecodePixelWidth = 80;
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.EndInit();
            bitmap.Freeze();
            return bitmap;
        }
        catch
        {
            return null;
        }
    }

    private void CaptureFromCamera()
    {
        if (!_cameraService.IsRunning)
        {
            _ttsService.Speak("摄像头未开启");
            return;
        }

        _currentMat?.Dispose();
        _currentMat = _cameraService.CaptureSnapshot();

        if (_currentMat != null)
        {
            CurrentImage = MatBitmapConverter.ToBitmapSource(_currentMat);
            Annotations.Clear();
            IsReAnnotating = false;
            StatusText = "已捕获图片,请绘制标注框";
            _ttsService.Speak("图片已捕获,请绘制标注框");
        }
    }

    private void LoadFromFile()
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Filter = "图片文件|*.jpg;*.jpeg;*.png;*.bmp|所有文件|*.*"
        };

        if (dialog.ShowDialog() == true)
        {
            _currentMat?.Dispose();
            _currentMat = Cv2.ImRead(dialog.FileName);

            if (_currentMat != null && !_currentMat.Empty())
            {
                CurrentImage = MatBitmapConverter.ToBitmapSource(_currentMat);
                Annotations.Clear();
                IsReAnnotating = false;
                StatusText = "已加载图片,请绘制标注框";
                _ttsService.Speak("图片已加载");
            }
        }
    }

    public void AddAnnotation(BoundingBox bbox)
    {
        if (SelectedObject != null)
        {
            bbox.Label = SelectedObject.ChineseName;
        }
        Annotations.Add(bbox);

        if (IsReAnnotating)
        {
            StatusText = $"重新标注模式 - 已绘制新框,点击提交完成修正";
        }
        else
        {
            StatusText = $"已添加 {Annotations.Count} 个标注";
        }
    }

    private async Task SubmitAnnotations()
    {
        if (_currentMat == null || SelectedObject == null || Annotations.Count == 0)
            return;

        // If re-annotating, update the specific sample
        if (IsReAnnotating && Annotations.Count > 0)
        {
            StatusText = "正在更新样本...";
            _ttsService.Speak("正在更新");

            var newBbox = Annotations[0];
            await _trainingService.ReAnnotateSampleAsync(
                _reAnnotatingSampleId, SelectedObject.Id, _currentMat, newBbox);

            StatusText = "样本已更新";
            _ttsService.Speak("样本已更新");
            IsReAnnotating = false;
            Annotations.Clear();
            await LoadSamplesForSelectedObject();
            return;
        }

        // Normal mode: add new samples
        StatusText = "正在保存训练样本...";
        _ttsService.Speak("正在保存");

        int saved = 0;
        foreach (var bbox in Annotations)
        {
            await _trainingService.AddTrainingSampleAsync(SelectedObject.Id, _currentMat, bbox);
            saved++;
        }

        StatusText = $"已保存 {saved} 个训练样本";
        _ttsService.Speak($"已保存{saved}个训练样本");
        Annotations.Clear();
        await LoadSamplesForSelectedObject();
    }

    private async Task DeleteSelectedSample()
    {
        if (SelectedSample == null) return;

        var id = SelectedSample.Id;
        await _trainingService.DeleteSampleAsync(id);
        _ttsService.Speak("样本已删除");
        StatusText = "样本已删除";

        ExistingSamples.Remove(SelectedSample);
        SelectedSample = null;
    }

    private async Task StartReAnnotate()
    {
        if (SelectedSample == null) return;

        // Load the original full image — since we only store the cropped region,
        // user needs to load/capture a new image and re-draw the box
        IsReAnnotating = true;
        _reAnnotatingSampleId = SelectedSample.Id;
        Annotations.Clear();

        StatusText = "重新标注模式: 请加载包含该物体的图片,然后绘制新的标注框";
        _ttsService.Speak("请加载图片并绘制新的标注框");

        await Task.CompletedTask;
    }

    public async Task RefreshObjects()
    {
        await LoadObjectsAsync();
    }
}
