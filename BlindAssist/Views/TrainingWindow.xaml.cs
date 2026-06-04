using System.Windows;
using BlindAssist.Services;
using BlindAssist.ViewModels;

namespace BlindAssist.Views;

public partial class TrainingWindow : Window
{
    public TrainingWindow(TrainingService trainingService, TTSService ttsService)
    {
        InitializeComponent();
        DataContext = new TrainingViewModel(trainingService, ttsService);
    }
}
