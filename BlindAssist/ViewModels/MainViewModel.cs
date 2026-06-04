using System.Windows;
using System.Windows.Media.Imaging;
using System.Windows.Input;
using BlindAssist.Helpers;
using BlindAssist.Models;
using BlindAssist.Services;
using OpenCvSharp;
using BlindAssist.Converters;

namespace BlindAssist.ViewModels;

public class MainViewModel : ViewModelBase, IDisposable
{
    private readonly CameraService _cameraService;
    private readonly InferenceService _inferenceService;
    private readonly TrainingService _trainingService;
    private readonly TTSService _ttsService;

    private BitmapSource? _currentFrame;
    private string _resultText = "按空格键开始识别";
    private bool _isRecognizing;
    private bool _isCameraRunning;

    public BitmapSource? CurrentFrame
    {
        get => _currentFrame;
        set => SetProperty(ref _currentFrame, value);
    }

    public string ResultText
    {
        get => _resultText;
        set => SetProperty(ref _resultText, value);
    }

    public bool IsRecognizing
    {
        get => _isRecognizing;
        set => SetProperty(ref _isRecognizing, value);
    }

    public bool IsCameraRunning
    {
        get => _isCameraRunning;
        set => SetProperty(ref _isCameraRunning, value);
    }

    public ICommand CaptureAndRecognizeCommand { get; }
    public ICommand ToggleCameraCommand { get; }
    public ICommand OpenAnnotationCommand { get; }
    public ICommand OpenTrainingCommand { get; }
    public ICommand StopSpeechCommand { get; }

    public MainViewModel(CameraService cameraService, InferenceService inferenceService,
        TrainingService trainingService, TTSService ttsService)
    {
        _cameraService = cameraService;
        _inferenceService = inferenceService;
        _trainingService = trainingService;
        _ttsService = ttsService;

        CaptureAndRecognizeCommand = new RelayCommand(
            async () => await CaptureAndRecognize(),
            () => IsCameraRunning && !IsRecognizing);

        ToggleCameraCommand = new RelayCommand(async () => await ToggleCamera());
        OpenAnnotationCommand = new RelayCommand(_ => OpenAnnotation(null));
        OpenTrainingCommand = new RelayCommand(_ => OpenTraining(null));
        StopSpeechCommand = new RelayCommand(() => _ttsService.Stop());

        _cameraService.FrameCaptured += OnFrameCaptured;
    }

    private void OnFrameCaptured(object? sender, Mat frame)
    {
        Application.Current?.Dispatcher.InvokeAsync(() =>
        {
            try
            {
                CurrentFrame = MatBitmapConverter.ToBitmapSource(frame);
            }
            catch { }
        });
    }

    public async Task StartCamera()
    {
        try
        {
            await _cameraService.StartAsync();
            IsCameraRunning = true;
            _ttsService.Speak("摄像头已开启");
        }
        catch (Exception ex)
        {
            _ttsService.Speak("摄像头打开失败");
            ResultText = $"错误: {ex.Message}";
        }
    }

    private async Task ToggleCamera()
    {
        if (IsCameraRunning)
        {
            _cameraService.Stop();
            IsCameraRunning = false;
            CurrentFrame = null;
            _ttsService.Speak("摄像头已关闭");
        }
        else
        {
            await StartCamera();
        }
    }

    private async Task CaptureAndRecognize()
    {
        if (IsRecognizing || !IsCameraRunning) return;

        IsRecognizing = true;
        ResultText = "正在识别...";
        _ttsService.Speak("正在识别");

        try
        {
            using var snapshot = _cameraService.CaptureSnapshot();
            if (snapshot == null)
            {
                _ttsService.Speak("拍照失败");
                ResultText = "拍照失败";
                return;
            }

            // Run custom object recognition and ImageNet classification in parallel
            var customTask = _trainingService.RecognizeCustomAsync(snapshot);
            var classifyTask = _inferenceService.ClassifyAsync(snapshot);

            await Task.WhenAll(customTask, classifyTask);

            var customResult = await customTask;
            var classifyResults = await classifyTask;

            RecognitionResult? finalResult = null;

            // Custom object wins if confidence is good
            if (customResult != null && customResult.Confidence > 0.65f)
            {
                finalResult = customResult;
            }
            else if (classifyResults.Count > 0 && classifyResults[0].confidence > 0.2f)
            {
                finalResult = new RecognitionResult
                {
                    ObjectName = classifyResults[0].label,
                    ChineseName = classifyResults[0].label,
                    Confidence = classifyResults[0].confidence,
                    IsCustomObject = false
                };
            }

            if (finalResult != null)
            {
                // Detect main object region via saliency for position estimation
                var bbox = DetectMainObjectRegion(snapshot);
                ObjectPosition position;
                if (bbox != null)
                {
                    position = GridPositionCalculator.Calculate(
                        snapshot.Width, snapshot.Height, bbox);
                }
                else
                {
                    position = GridPositionCalculator.CalculateFromImageCenter(
                        snapshot.Width, snapshot.Height);
                }
                finalResult.Position = position;

                var description = ChinesePositionMapper.ToChineseDescription(
                    position, finalResult.ChineseName);

                ResultText = $"{description} (置信度: {finalResult.Confidence:P0})";
                _ttsService.Speak(description);
            }
            else
            {
                ResultText = "未能识别物体";
                _ttsService.Speak("未能识别物体");
            }
        }
        catch (Exception ex)
        {
            ResultText = $"识别错误: {ex.Message}";
            _ttsService.Speak("识别出错,请重试");
        }
        finally
        {
            IsRecognizing = false;
        }
    }

    private void OpenAnnotation(object? param)
    {
        var window = new Views.AnnotationWindow(_cameraService, _inferenceService, _trainingService, _ttsService);
        window.Show();
    }

    private void OpenTraining(object? param)
    {
        var window = new Views.TrainingWindow(_trainingService, _ttsService);
        window.Show();
    }

    /// <summary>
    /// Detect the main object region using simple background subtraction / thresholding.
    /// Returns a BoundingBox of the largest foreground blob, or null if detection fails.
    /// </summary>
    private static BoundingBox? DetectMainObjectRegion(Mat image)
    {
        try
        {
            using var gray = new Mat();
            Cv2.CvtColor(image, gray, ColorConversionCodes.BGR2GRAY);

            using var blurred = new Mat();
            Cv2.GaussianBlur(gray, blurred, new Size(21, 21), 0);

            // Adaptive threshold to find foreground
            using var thresh = new Mat();
            Cv2.AdaptiveThreshold(blurred, thresh, 255,
                AdaptiveThresholdTypes.GaussianC,
                ThresholdTypes.BinaryInv, 51, 10);

            // Morphological close to merge nearby regions
            using var kernel = Cv2.GetStructuringElement(MorphShapes.Ellipse, new Size(15, 15));
            using var closed = new Mat();
            Cv2.MorphologyEx(thresh, closed, MorphTypes.Close, kernel);

            // Find contours
            Cv2.FindContours(closed, out var contours, out _, RetrievalModes.External,
                ContourApproximationModes.ApproxSimple);

            if (contours.Length == 0) return null;

            // Find largest contour by area
            double maxArea = 0;
            int maxIdx = -1;
            for (int i = 0; i < contours.Length; i++)
            {
                var area = Cv2.ContourArea(contours[i]);
                if (area > maxArea)
                {
                    maxArea = area;
                    maxIdx = i;
                }
            }

            if (maxIdx < 0) return null;

            // Minimum area filter: ignore if blob is too small (< 1% of image)
            var imageArea = image.Width * (double)image.Height;
            if (maxArea < imageArea * 0.01) return null;

            var rect = Cv2.BoundingRect(contours[maxIdx]);

            return new BoundingBox
            {
                X = rect.X,
                Y = rect.Y,
                Width = rect.Width,
                Height = rect.Height
            };
        }
        catch
        {
            return null;
        }
    }

    public void Dispose()
    {
        _cameraService.FrameCaptured -= OnFrameCaptured;
    }
}
