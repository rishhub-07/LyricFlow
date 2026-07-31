#nullable disable
using Microsoft.UI.Xaml;
using WinRT.Interop;
using System;
using System.Runtime.InteropServices;
using LyricFlow.Models;
using LyricFlow.Services;
using WinUIEx;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.Graphics.Canvas.Effects;
using System.Numerics;

namespace LyricFlow;

public sealed partial class MainWindow : WindowEx
{
    public PlayerState ViewModel { get; }
    private MediaSessionService _mediaSessionService;
    private DispatcherTimer _timer;

    private Compositor _compositor;
    private ContainerVisual _glowVisualContainer;
    private CompositionLinearGradientBrush _sweepMask;
    private SpriteVisual _innerGlowVisual;
    private SpriteVisual _outerGlowVisual;
    private SpriteVisual _bloomVisual;
    private DropShadow _innerGlowShadow;
    private DropShadow _outerGlowShadow;
    private DropShadow _bloomShadow;

    public MainWindow()
    {
        InitializeComponent();

        ViewModel = new PlayerState();
        _mediaSessionService = new MediaSessionService(ViewModel, this.DispatcherQueue);

        IsAlwaysOnTop = true;
        IsTitleBarVisible = false;
        IsMinimizable = false;
        IsMaximizable = false;
        IsResizable = false;

        SetupClickThrough();

        // Attach to the UI element's Loaded event instead of the Window
        GlowHost.Loaded += MainWindow_Loaded;

        _timer = new DispatcherTimer();
        _timer.Interval = TimeSpan.FromMilliseconds(16); // ~60fps
        _timer.Tick += Timer_Tick;
        _timer.Start();

        _ = _mediaSessionService.StartAsync();
    }

    private void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        SetupCompositionGlow();
        ViewModel.PropertyChanged += ViewModel_PropertyChanged;
        SettingsService.Instance.SettingsChanged += (s, ev) => 
        {
            this.DispatcherQueue.TryEnqueue(() => UpdateGlowColors());
        };
    }

    private void ViewModel_PropertyChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(PlayerState.GlowColorAsUIColor) ||
            e.PropertyName == nameof(PlayerState.EnableOuterGlow))
        {
            UpdateGlowColors();
        }
    }

    private void UpdateGlowColors()
    {
        if (_outerGlowShadow == null) return;
        if (!ViewModel.EnableOuterGlow)
        {
            _outerGlowShadow.Color = Microsoft.UI.Colors.Transparent;
            _bloomShadow.Color = Microsoft.UI.Colors.Transparent;
        }
        else
        {
            _outerGlowShadow.Color = ViewModel.GlowColorAsUIColor;
            _bloomShadow.Color = ViewModel.GlowColorAsUIColor;
        }
    }

    private void SetupCompositionGlow()
    {
        _compositor = ElementCompositionPreview.GetElementVisual(GlowHost).Compositor;
        _glowVisualContainer = _compositor.CreateContainerVisual();
        ElementCompositionPreview.SetElementChildVisual(GlowHost, _glowVisualContainer);

        _sweepMask = _compositor.CreateLinearGradientBrush();
        _sweepMask.StartPoint = new Vector2(0, 0);
        _sweepMask.EndPoint = new Vector2(1, 0);

        var colorStop = _compositor.CreateColorGradientStop();
        colorStop.Offset = 0f;
        colorStop.Color = Microsoft.UI.Colors.White;

        var transparentStop = _compositor.CreateColorGradientStop();
        transparentStop.Offset = 0.1f;
        transparentStop.Color = Microsoft.UI.Colors.Transparent;

        var transparentStopEnd = _compositor.CreateColorGradientStop();
        transparentStopEnd.Offset = 1f;
        transparentStopEnd.Color = Microsoft.UI.Colors.Transparent;

        _sweepMask.ColorStops.Add(colorStop);
        _sweepMask.ColorStops.Add(transparentStop);
        _sweepMask.ColorStops.Add(transparentStopEnd);

        _innerGlowVisual = CreateGlowLayer(8f, 0.7f, Microsoft.UI.Colors.White, out _innerGlowShadow);
        _outerGlowVisual = CreateGlowLayer(24f, 0.3f, ViewModel.GlowColorAsUIColor, out _outerGlowShadow);
        _bloomVisual = CreateGlowLayer(60f, 0.1f, ViewModel.GlowColorAsUIColor, out _bloomShadow);

        _glowVisualContainer.Children.InsertAtBottom(_bloomVisual);
        _glowVisualContainer.Children.InsertAtTop(_outerGlowVisual);
        _glowVisualContainer.Children.InsertAtTop(_innerGlowVisual);

        UpdateGlowColors();
        BaseLyricsText_SizeChanged(null, null);
    }

    private SpriteVisual CreateGlowLayer(float blur, float opacity, Windows.UI.Color initialColor, out DropShadow dropShadow)
    {
        var visual = _compositor.CreateSpriteVisual();
        
        var maskEffect = new AlphaMaskEffect
        {
            Source = new CompositionEffectSourceParameter("TextMask"),
            AlphaMask = new CompositionEffectSourceParameter("SweepMask")
        };

        var factory = _compositor.CreateEffectFactory(maskEffect);
        var maskBrush = factory.CreateBrush();
        
        maskBrush.SetSourceParameter("TextMask", BaseLyricsText.GetAlphaMask());
        maskBrush.SetSourceParameter("SweepMask", _sweepMask);
        
        dropShadow = _compositor.CreateDropShadow();
        dropShadow.Mask = maskBrush;
        dropShadow.Color = initialColor;
        dropShadow.BlurRadius = blur;
        dropShadow.Opacity = opacity;

        visual.Shadow = dropShadow;
        return visual;
    }

    private void BaseLyricsText_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        float w = (float)BaseLyricsText.ActualWidth;
        float h = (float)BaseLyricsText.ActualHeight;
        if (w == 0 || h == 0) return;

        var newSize = new Vector2(w, h);
        
        if (_glowVisualContainer != null)
        {
            _glowVisualContainer.Size = newSize;
            _glowVisualContainer.CenterPoint = new Vector3(w / 2, h / 2, 0);
        }

        if (_innerGlowVisual != null) _innerGlowVisual.Size = newSize;
        if (_outerGlowVisual != null) _outerGlowVisual.Size = newSize;
        if (_bloomVisual != null) _bloomVisual.Size = newSize;
        
        GlowHost.Width = w;
        GlowHost.Height = h;
    }

    private void AnimateLineChange()
    {
        if (_glowVisualContainer == null) return;

        var springScale = _compositor.CreateSpringVector3Animation();
        springScale.Target = "Scale";
        springScale.InitialValue = new Vector3(0.95f, 0.95f, 1f);
        springScale.FinalValue = new Vector3(1f, 1f, 1f);
        springScale.DampingRatio = 0.4f;
        springScale.Period = TimeSpan.FromMilliseconds(300);

        var opacityAnim = _compositor.CreateScalarKeyFrameAnimation();
        opacityAnim.Target = "Opacity";
        opacityAnim.InsertKeyFrame(0f, 0f);
        opacityAnim.InsertKeyFrame(0.5f, 1f);
        opacityAnim.InsertKeyFrame(1f, 1f);
        opacityAnim.Duration = TimeSpan.FromMilliseconds(300);

        _glowVisualContainer.StartAnimation("Scale", springScale);
        _glowVisualContainer.StartAnimation("Opacity", opacityAnim);
    }

    private void Timer_Tick(object sender, object e)
    {
        var pos = ViewModel.GetRealtimePosition();

        if (ViewModel.CurrentLyrics != null && ViewModel.CurrentLyrics.IsSynchronized)
        {
            string activeLine = "";
            double progress = 0;

            for (int i = 0; i < ViewModel.CurrentLyrics.Lines.Count; i++)
            {
                var line = ViewModel.CurrentLyrics.Lines[i];
                if (pos >= line.StartTime)
                {
                    activeLine = line.Text;

                    var nextLineTime = (i + 1 < ViewModel.CurrentLyrics.Lines.Count) 
                        ? ViewModel.CurrentLyrics.Lines[i + 1].StartTime 
                        : line.StartTime + TimeSpan.FromSeconds(5);

                    if (line.Words != null && line.Words.Count > 0)
                    {
                        var lastWord = line.Words[^1];
                        var duration = lastWord.StartTime - line.StartTime;
                        if (duration.TotalMilliseconds <= 0) duration = TimeSpan.FromMilliseconds(1);
                        progress = (pos - line.StartTime).TotalMilliseconds / duration.TotalMilliseconds;
                    }
                    else
                    {
                        var duration = nextLineTime - line.StartTime;
                        if (duration.TotalMilliseconds <= 0) duration = TimeSpan.FromMilliseconds(1);
                        progress = (pos - line.StartTime).TotalMilliseconds / duration.TotalMilliseconds;
                    }
                }
                else
                {
                    break;
                }
            }

            progress = Math.Clamp(progress, 0, 1);

            if (ViewModel.ActiveLyricLine != activeLine)
            {
                ViewModel.ActiveLyricLine = activeLine;
                AnimateLineChange();
            }

            ViewModel.HighlightProgress = progress;

            if (ViewModel.SungWhiteBrush != null)
            {
                ViewModel.SungWhiteBrush.GradientStops[0].Offset = progress;
                ViewModel.SungWhiteBrush.GradientStops[1].Offset = Math.Min(1.0, progress + 0.1);
            }

            if (_sweepMask != null && _sweepMask.ColorStops.Count >= 2)
            {
                _sweepMask.ColorStops[0].Offset = (float)progress;
                _sweepMask.ColorStops[1].Offset = (float)Math.Min(1.0, progress + 0.1);
            }
        }
    }

    private void ToggleLyrics_Click(object sender, RoutedEventArgs e)
    {
        if (this.AppWindow.IsVisible)
        {
            this.AppWindow.Hide();
        }
        else
        {
            this.AppWindow.Show();
            SetupClickThrough();
        }
    }

    private void Settings_Click(object sender, RoutedEventArgs e)
    {
        var settings = new SettingsWindow();
        settings.Activate();
    }

    private void LyricsContainer_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (ViewModel != null)
        {
            ViewModel.UpdateScreenHeight(e.NewSize.Height);
        }
    }

    private void Exit_Click(object sender, RoutedEventArgs e)
    {
        Application.Current.Exit();
    }

    private void SetupClickThrough()
    {
        var hWnd = WindowNative.GetWindowHandle(this);
        int exStyle = GetWindowLong(hWnd, GWL_EXSTYLE);
        
        // Add WS_EX_NOACTIVATE to prevent the window from taking focus and losing topmost
        SetWindowLong(hWnd, GWL_EXSTYLE, exStyle | WS_EX_LAYERED | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE);

        int borderColor = DWM_COLOR_NONE;
        DwmSetWindowAttribute(hWnd, DWMWA_BORDER_COLOR, ref borderColor, sizeof(int));
        
        if (this.AppWindow.Presenter is Microsoft.UI.Windowing.OverlappedPresenter presenter)
        {
            presenter.SetBorderAndTitleBar(false, false);
            presenter.IsAlwaysOnTop = true;
        }
        
        int w = GetSystemMetrics(SM_CXSCREEN);
        int h = GetSystemMetrics(SM_CYSCREEN);
        this.MoveAndResize(0, 0, w, h);
        
        SetWindowPos(hWnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_SHOWWINDOW | SWP_NOACTIVATE);
    }

    // --- P/Invoke declarations ---

    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int nIndex);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll")]
    private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

    // --- Constants ---
    private const int SM_CXSCREEN = 0;
    private const int SM_CYSCREEN = 1;
    private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
    private const uint SWP_NOSIZE = 0x0001;
    private const uint SWP_NOMOVE = 0x0002;
    private const uint SWP_SHOWWINDOW = 0x0040;
    private const uint SWP_NOACTIVATE = 0x0010;
    private const int DWMWA_BORDER_COLOR = 34;
    private const int DWM_COLOR_NONE = unchecked((int)0xFFFFFFFE);
    private const int GWL_EXSTYLE = -20;
    private const int WS_EX_LAYERED = 0x80000;
    private const int WS_EX_TRANSPARENT = 0x20;
    private const int WS_EX_TOOLWINDOW = 0x00000080;
    private const int WS_EX_NOACTIVATE = 0x08000000;
}
