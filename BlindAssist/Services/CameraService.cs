using OpenCvSharp;

namespace BlindAssist.Services;

public class CameraService : IDisposable
{
    private VideoCapture? _capture;
    private CancellationTokenSource? _cts;
    private Task? _captureTask;
    private Mat? _currentFrame;
    private readonly object _frameLock = new();

    public event EventHandler<Mat>? FrameCaptured;
    public bool IsRunning { get; private set; }

    public async Task StartAsync(int cameraIndex = 0)
    {
        if (IsRunning) return;

        _capture = new VideoCapture(cameraIndex);
        if (!_capture.IsOpened())
        {
            _capture.Dispose();
            _capture = null;
            throw new InvalidOperationException("无法打开摄像头");
        }

        _capture.Set(VideoCaptureProperties.FrameWidth, 640);
        _capture.Set(VideoCaptureProperties.FrameHeight, 480);

        IsRunning = true;
        _cts = new CancellationTokenSource();

        _captureTask = Task.Run(() => CaptureLoop(_cts.Token));
        await Task.CompletedTask;
    }

    private void CaptureLoop(CancellationToken token)
    {
        var frame = new Mat();

        while (!token.IsCancellationRequested)
        {
            if (_capture == null || !_capture.Read(frame) || frame.Empty())
            {
                Thread.Sleep(10);
                continue;
            }

            lock (_frameLock)
            {
                _currentFrame?.Dispose();
                _currentFrame = frame.Clone();
            }

            FrameCaptured?.Invoke(this, frame);
            Thread.Sleep(33); // ~30fps
        }

        frame.Dispose();
    }

    public Mat? CaptureSnapshot()
    {
        lock (_frameLock)
        {
            return _currentFrame?.Clone();
        }
    }

    public void Stop()
    {
        if (!IsRunning) return;

        _cts?.Cancel();
        _captureTask?.Wait(TimeSpan.FromSeconds(2));

        _capture?.Release();
        _capture?.Dispose();
        _capture = null;

        lock (_frameLock)
        {
            _currentFrame?.Dispose();
            _currentFrame = null;
        }

        IsRunning = false;
    }

    public void Dispose()
    {
        Stop();
        _cts?.Dispose();
    }
}
