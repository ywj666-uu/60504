using System.IO;
using System.Windows;
using BlindAssist.Services;
using BlindAssist.ViewModels;
using BlindAssist.Views;

namespace BlindAssist;

public partial class App : Application
{
    private CameraService? _cameraService;
    private InferenceService? _inferenceService;
    private TTSService? _ttsService;
    private TrainingService? _trainingService;
    private DatabaseService? _dbService;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _ttsService = new TTSService();
        _ttsService.Speak("应用正在启动");

        // Initialize database
        _dbService = new DatabaseService();
        await _dbService.InitializeAsync();

        // Initialize inference
        _inferenceService = new InferenceService();
        var modelPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Assets", "Models", "mobilenetv2-7.onnx");
        var labelsPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Resources", "Labels", "imagenet_labels_cn.json");

        if (File.Exists(modelPath))
        {
            try
            {
                _inferenceService.LoadModel(modelPath, labelsPath);
            }
            catch (Exception ex)
            {
                _ttsService.Speak("模型加载失败");
                MessageBox.Show($"模型加载失败: {ex.Message}\n请确保 mobilenetv2-7.onnx 文件位于 Assets/Models/ 目录下。",
                    "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
        else
        {
            _ttsService.Speak("模型文件未找到,仅自定义物体识别可用");
            MessageBox.Show(
                "未找到 ONNX 模型文件。\n\n" +
                "请下载 mobilenetv2-7.onnx 并放置到:\n" +
                $"{modelPath}\n\n" +
                "下载地址: https://github.com/onnx/models/tree/main/validated/vision/classification/mobilenet\n\n" +
                "应用将以仅自定义物体识别模式运行。",
                "模型文件缺失", MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        // Initialize training service
        _trainingService = new TrainingService(_dbService, _inferenceService);
        await _trainingService.LoadAsync();

        // Initialize camera
        _cameraService = new CameraService();

        // Create and show main window
        var mainViewModel = new MainViewModel(_cameraService, _inferenceService, _trainingService, _ttsService);
        var mainWindow = new MainWindow(mainViewModel);
        mainWindow.Show();

        _ttsService.Speak("应用已启动,按空格键开始识别");
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _cameraService?.Dispose();
        _inferenceService?.Dispose();
        _ttsService?.Dispose();
        base.OnExit(e);
    }
}
