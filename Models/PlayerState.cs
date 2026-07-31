#nullable disable
using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using Microsoft.UI.Xaml.Media;

namespace LyricFlow.Models;

public class PlayerState : INotifyPropertyChanged
{
    private string _title = "Waiting for Spotify...";
    private string _artist = "";

    private Microsoft.UI.Dispatching.DispatcherQueue _dispatcherQueue;

    public PlayerState()
    {
        _dispatcherQueue = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread();
        LyricFlow.Services.SettingsService.Instance.SettingsChanged += (s, e) => 
        {
            if (_dispatcherQueue != null)
                _dispatcherQueue.TryEnqueue(() => UpdateFromSettings());
            else
                UpdateFromSettings();
        };
        UpdateFromSettings();
    }

    private void UpdateFromSettings()
    {
        var settings = LyricFlow.Services.SettingsService.Instance.CurrentSettings;
        FontSize = settings.FontSize;
        EnableOuterGlow = settings.EnableOuterGlow;
        GlowColor = settings.GlowColor;
        VerticalPositionPercentage = settings.VerticalPositionPercentage;
        UpdateFontFamily(settings.FontFamily);
    }

    private void UpdateFontFamily(string fontName)
    {
        string path = fontName switch
        {
            "Permanent Marker" => "ms-appx:///Assets/PermanentMarker.ttf#Permanent Marker",
            "Poppins" => "ms-appx:///Assets/Poppins.ttf#Poppins",
            "Dancing Script" => "ms-appx:///Assets/DancingScript.ttf#Dancing Script",
            "Outfit" => "ms-appx:///Assets/Outfit.ttf#Outfit",
            _ => "ms-appx:///Assets/Outfit.ttf#Outfit"
        };
        LyricsFontFamily = new Microsoft.UI.Xaml.Media.FontFamily(path);
    }

    private double _fontSize = 72;
    public double FontSize
    {
        get => _fontSize;
        set => SetProperty(ref _fontSize, value);
    }

    private bool _enableOuterGlow = true;
    public bool EnableOuterGlow
    {
        get => _enableOuterGlow;
        set => SetProperty(ref _enableOuterGlow, value);
    }

    private string _glowColor = "#FF00FF";
    public string GlowColor
    {
        get => _glowColor;
        set 
        {
            if (SetProperty(ref _glowColor, value))
            {
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(GlowColorAsUIColor)));
            }
        }
    }

    public Windows.UI.Color GlowColorAsUIColor
    {
        get
        {
            try
            {
                var hex = _glowColor.Replace("#", "");
                if (hex.Length == 6) hex = "FF" + hex;
                byte a = Convert.ToByte(hex.Substring(0, 2), 16);
                byte r = Convert.ToByte(hex.Substring(2, 2), 16);
                byte g = Convert.ToByte(hex.Substring(4, 2), 16);
                byte b = Convert.ToByte(hex.Substring(6, 2), 16);
                return Windows.UI.Color.FromArgb(a, r, g, b);
            }
            catch
            {
                return Microsoft.UI.Colors.White;
            }
        }
    }

    public Microsoft.UI.Xaml.Media.LinearGradientBrush SungWhiteBrush { get; } = new Microsoft.UI.Xaml.Media.LinearGradientBrush()
    {
        StartPoint = new Windows.Foundation.Point(0, 0),
        EndPoint = new Windows.Foundation.Point(1, 0),
        GradientStops = 
        {
            new Microsoft.UI.Xaml.Media.GradientStop() { Color = Microsoft.UI.Colors.White, Offset = 0 },
            new Microsoft.UI.Xaml.Media.GradientStop() { Color = Windows.UI.Color.FromArgb(68, 255, 255, 255), Offset = 0.1 },
            new Microsoft.UI.Xaml.Media.GradientStop() { Color = Windows.UI.Color.FromArgb(68, 255, 255, 255), Offset = 1 }
        }
    };

    private double _verticalPositionPercentage = 15;
    public double VerticalPositionPercentage
    {
        get => _verticalPositionPercentage;
        set
        {
            if (SetProperty(ref _verticalPositionPercentage, value))
            {
                UpdateLyricsMargin();
            }
        }
    }

    private Microsoft.UI.Xaml.Thickness _lyricsMargin;
    public Microsoft.UI.Xaml.Thickness LyricsMargin
    {
        get => _lyricsMargin;
        set => SetProperty(ref _lyricsMargin, value);
    }

    private Microsoft.UI.Xaml.Media.FontFamily _lyricsFontFamily = new("ms-appx:///Assets/Outfit.ttf#Outfit");
    public Microsoft.UI.Xaml.Media.FontFamily LyricsFontFamily
    {
        get => _lyricsFontFamily;
        set => SetProperty(ref _lyricsFontFamily, value);
    }
    
    private double _screenHeight = 1080;
    public void UpdateScreenHeight(double height)
    {
        _screenHeight = height;
        UpdateLyricsMargin();
    }

    private void UpdateLyricsMargin()
    {
        double topMargin = (_verticalPositionPercentage / 100.0) * _screenHeight;
        LyricsMargin = new Microsoft.UI.Xaml.Thickness(0, topMargin, 0, 0);
    }

    private TimeSpan _position = TimeSpan.Zero;
    private TimeSpan _duration = TimeSpan.Zero;
    private bool _isPlaying = false;
    private DateTimeOffset _lastUpdatedTime;
    
    private LyricsData _currentLyrics;
    public LyricsData CurrentLyrics
    {
        get => _currentLyrics;
        set => SetProperty(ref _currentLyrics, value);
    }

    private string _activeLyricLine = "";
    public string ActiveLyricLine
    {
        get => _activeLyricLine;
        set => SetProperty(ref _activeLyricLine, value);
    }
    
    private double _highlightProgress = 0;
    public double HighlightProgress
    {
        get => _highlightProgress;
        set => SetProperty(ref _highlightProgress, value);
    }
    
    public DateTimeOffset LastUpdatedTime
    {
        get => _lastUpdatedTime;
        set => SetProperty(ref _lastUpdatedTime, value);
    }

    public string Title
    {
        get => _title;
        set => SetProperty(ref _title, value);
    }

    public string Artist
    {
        get => _artist;
        set => SetProperty(ref _artist, value);
    }

    public TimeSpan Position
    {
        get => _position;
        set => SetProperty(ref _position, value);
    }

    public TimeSpan Duration
    {
        get => _duration;
        set => SetProperty(ref _duration, value);
    }

    public bool IsPlaying
    {
        get => _isPlaying;
        set => SetProperty(ref _isPlaying, value);
    }

    public TimeSpan GetRealtimePosition()
    {
        if (!IsPlaying) return Position;
        
        var elapsedSinceLastUpdate = DateTimeOffset.Now - LastUpdatedTime;
        var estimatedPosition = Position + elapsedSinceLastUpdate;
        
        return estimatedPosition > Duration ? Duration : estimatedPosition;
    }

    public event PropertyChangedEventHandler PropertyChanged;

    protected bool SetProperty<T>(ref T storage, T value, [CallerMemberName] string propertyName = null)
    {
        if (Equals(storage, value))
            return false;

        storage = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        return true;
    }
}
