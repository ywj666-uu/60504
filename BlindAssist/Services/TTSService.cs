using System.Speech.Synthesis;

namespace BlindAssist.Services;

public class TTSService : IDisposable
{
    private readonly SpeechSynthesizer _synthesizer;

    public TTSService()
    {
        _synthesizer = new SpeechSynthesizer();
        _synthesizer.SetOutputToDefaultAudioDevice();
        _synthesizer.Rate = 1;
        _synthesizer.Volume = 100;

        TrySetChineseVoice();
    }

    private void TrySetChineseVoice()
    {
        var voices = _synthesizer.GetInstalledVoices();
        var chineseVoice = voices.FirstOrDefault(v =>
            v.VoiceInfo.Culture.Name.StartsWith("zh", StringComparison.OrdinalIgnoreCase));

        if (chineseVoice != null)
        {
            _synthesizer.SelectVoice(chineseVoice.VoiceInfo.Name);
        }
    }

    public void Speak(string text)
    {
        _synthesizer.SpeakAsyncCancelAll();
        _synthesizer.SpeakAsync(text);
    }

    public void SpeakSync(string text)
    {
        _synthesizer.SpeakAsyncCancelAll();
        _synthesizer.Speak(text);
    }

    public void Stop()
    {
        _synthesizer.SpeakAsyncCancelAll();
    }

    public void SetRate(int rate)
    {
        _synthesizer.Rate = Math.Clamp(rate, -10, 10);
    }

    public void SetVolume(int volume)
    {
        _synthesizer.Volume = Math.Clamp(volume, 0, 100);
    }

    public void Dispose()
    {
        _synthesizer.Dispose();
    }
}
