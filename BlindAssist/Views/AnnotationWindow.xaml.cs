using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using BlindAssist.Models;
using BlindAssist.Services;
using BlindAssist.ViewModels;

namespace BlindAssist.Views;

public partial class AnnotationWindow : Window
{
    private readonly AnnotationViewModel _viewModel;
    private Point _startPoint;
    private Rectangle? _currentRect;
    private bool _isDrawing;

    public AnnotationWindow(CameraService cameraService, InferenceService inferenceService,
        TrainingService trainingService, TTSService ttsService)
    {
        InitializeComponent();
        _viewModel = new AnnotationViewModel(cameraService, inferenceService, trainingService, ttsService);
        DataContext = _viewModel;
    }

    private void Canvas_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (_viewModel.CurrentImage == null) return;

        _isDrawing = true;
        _startPoint = e.GetPosition(AnnotationCanvas);

        _currentRect = new Rectangle
        {
            Stroke = Brushes.Lime,
            StrokeThickness = 2,
            StrokeDashArray = new DoubleCollection { 4, 2 },
            Fill = new SolidColorBrush(Color.FromArgb(30, 0, 255, 0))
        };

        Canvas.SetLeft(_currentRect, _startPoint.X);
        Canvas.SetTop(_currentRect, _startPoint.Y);
        AnnotationCanvas.Children.Add(_currentRect);

        AnnotationCanvas.CaptureMouse();
    }

    private void Canvas_MouseMove(object sender, MouseEventArgs e)
    {
        if (!_isDrawing || _currentRect == null) return;

        var pos = e.GetPosition(AnnotationCanvas);

        var x = Math.Min(pos.X, _startPoint.X);
        var y = Math.Min(pos.Y, _startPoint.Y);
        var w = Math.Abs(pos.X - _startPoint.X);
        var h = Math.Abs(pos.Y - _startPoint.Y);

        Canvas.SetLeft(_currentRect, x);
        Canvas.SetTop(_currentRect, y);
        _currentRect.Width = w;
        _currentRect.Height = h;
    }

    private void Canvas_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_isDrawing || _currentRect == null) return;

        _isDrawing = false;
        AnnotationCanvas.ReleaseMouseCapture();

        var canvasWidth = AnnotationCanvas.ActualWidth;
        var canvasHeight = AnnotationCanvas.ActualHeight;

        if (_viewModel.CurrentImage == null || canvasWidth == 0 || canvasHeight == 0)
            return;

        var imgWidth = _viewModel.CurrentImage.PixelWidth;
        var imgHeight = _viewModel.CurrentImage.PixelHeight;

        // Convert canvas coordinates to image coordinates
        var scaleX = imgWidth / canvasWidth;
        var scaleY = imgHeight / canvasHeight;

        var x = Canvas.GetLeft(_currentRect) * scaleX;
        var y = Canvas.GetTop(_currentRect) * scaleY;
        var w = _currentRect.Width * scaleX;
        var h = _currentRect.Height * scaleY;

        if (w < 10 || h < 10)
        {
            AnnotationCanvas.Children.Remove(_currentRect);
            _currentRect = null;
            return;
        }

        // Finalize the rectangle style
        _currentRect.Stroke = Brushes.LimeGreen;
        _currentRect.StrokeDashArray = null;
        _currentRect.StrokeThickness = 3;

        var bbox = new BoundingBox
        {
            X = x,
            Y = y,
            Width = w,
            Height = h
        };

        _viewModel.AddAnnotation(bbox);
        _currentRect = null;
    }
}
