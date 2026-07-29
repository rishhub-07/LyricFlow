#nullable disable
using System;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Windows.Media.Control;
using LyricFlow.Models;
using Microsoft.UI.Dispatching;

namespace LyricFlow.Services;

public class MediaSessionService : IDisposable
{
    private GlobalSystemMediaTransportControlsSessionManager _sessionManager;
    private GlobalSystemMediaTransportControlsSession _currentSession;
    private readonly PlayerState _playerState;
    private readonly DispatcherQueue _dispatcherQueue;
    private readonly LyricsService _lyricsService = new LyricsService();

    public MediaSessionService(PlayerState playerState, DispatcherQueue dispatcherQueue)
    {
        _playerState = playerState;
        _dispatcherQueue = dispatcherQueue;
    }

    public async Task StartAsync()
    {
        _sessionManager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
        
        if (_sessionManager != null)
        {
            _sessionManager.SessionsChanged += SessionManager_SessionsChanged;
            UpdateCurrentSession();
        }
    }

    private void SessionManager_SessionsChanged(GlobalSystemMediaTransportControlsSessionManager sender, SessionsChangedEventArgs args)
    {
        UpdateCurrentSession();
    }

    private void UpdateCurrentSession()
    {
        var activeSession = _sessionManager.GetCurrentSession();
        
        if (activeSession != _currentSession)
        {
            if (_currentSession != null)
            {
                _currentSession.MediaPropertiesChanged -= Session_MediaPropertiesChanged;
                _currentSession.TimelinePropertiesChanged -= Session_TimelinePropertiesChanged;
                _currentSession.PlaybackInfoChanged -= Session_PlaybackInfoChanged;
            }

            _currentSession = activeSession;

            if (_currentSession != null)
            {
                _currentSession.MediaPropertiesChanged += Session_MediaPropertiesChanged;
                _currentSession.TimelinePropertiesChanged += Session_TimelinePropertiesChanged;
                _currentSession.PlaybackInfoChanged += Session_PlaybackInfoChanged;
                
                // Initial update
                _ = UpdateMediaPropertiesAsync();
                UpdateTimelineProperties();
                UpdatePlaybackInfo();
            }
            else
            {
                // No media playing
                _dispatcherQueue.TryEnqueue(() => 
                {
                    _playerState.Title = "Waiting for media...";
                    _playerState.Artist = "";
                    _playerState.IsPlaying = false;
                    _playerState.Position = TimeSpan.Zero;
                    _playerState.Duration = TimeSpan.Zero;
                });
            }
        }
    }

    private void Session_PlaybackInfoChanged(GlobalSystemMediaTransportControlsSession sender, PlaybackInfoChangedEventArgs args)
    {
        UpdatePlaybackInfo();
    }

    private void Session_TimelinePropertiesChanged(GlobalSystemMediaTransportControlsSession sender, TimelinePropertiesChangedEventArgs args)
    {
        UpdateTimelineProperties();
    }

    private async void Session_MediaPropertiesChanged(GlobalSystemMediaTransportControlsSession sender, MediaPropertiesChangedEventArgs args)
    {
        await UpdateMediaPropertiesAsync();
    }

    private async Task UpdateMediaPropertiesAsync()
    {
        if (_currentSession == null) return;

        try
        {
            var mediaProperties = await _currentSession.TryGetMediaPropertiesAsync();
            if (mediaProperties != null)
            {
                var title = mediaProperties.Title;
                var artist = mediaProperties.Artist;

                _dispatcherQueue.TryEnqueue(() => 
                {
                    _playerState.Title = title;
                    _playerState.Artist = artist;
                    _playerState.CurrentLyrics = null;
                    _playerState.ActiveLyricLine = "";
                });

                var dominantColorHex = await GetAverageColorAsync(mediaProperties.Thumbnail);
                if (!string.IsNullOrEmpty(dominantColorHex))
                {
                    _dispatcherQueue.TryEnqueue(() => 
                    {
                        if (_playerState.Title == title)
                        {
                            _playerState.GlowColor = dominantColorHex;
                        }
                    });
                }

                var lyrics = await _lyricsService.FetchLyricsAsync(title, artist);
                if (lyrics != null)
                {
                    _dispatcherQueue.TryEnqueue(() => 
                    {
                        // Check if the song is still the same before applying
                        if (_playerState.Title == title && _playerState.Artist == artist)
                        {
                            _playerState.CurrentLyrics = lyrics;
                        }
                    });
                }
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Error getting media properties: {ex.Message}");
        }
    }

    private async Task<string> GetAverageColorAsync(Windows.Storage.Streams.IRandomAccessStreamReference thumbnailRef)
    {
        if (thumbnailRef == null) return null;
        try
        {
            using var stream = await thumbnailRef.OpenReadAsync();
            var decoder = await Windows.Graphics.Imaging.BitmapDecoder.CreateAsync(stream);
            var transform = new Windows.Graphics.Imaging.BitmapTransform { ScaledWidth = 1, ScaledHeight = 1 };
            var pixelData = await decoder.GetPixelDataAsync(
                Windows.Graphics.Imaging.BitmapPixelFormat.Bgra8,
                Windows.Graphics.Imaging.BitmapAlphaMode.Premultiplied,
                transform,
                Windows.Graphics.Imaging.ExifOrientationMode.RespectExifOrientation,
                Windows.Graphics.Imaging.ColorManagementMode.DoNotColorManage);
            
            var bytes = pixelData.DetachPixelData();
            if (bytes.Length >= 4)
            {
                byte b = bytes[0];
                byte g = bytes[1];
                byte r = bytes[2];
                // Boost brightness and saturation slightly for a better neon glow
                return BoostColorForGlow(r, g, b);
            }
        }
        catch { }
        return null;
    }

    private string BoostColorForGlow(byte r, byte g, byte b)
    {
        // Simple boost to ensure it's not too dark
        float h, s, v;
        ColorToHSV(r, g, b, out h, out s, out v);
        
        // Boost saturation and value for a better neon look
        s = Math.Clamp(s * 1.5f, 0.5f, 1.0f);
        v = Math.Clamp(v * 1.5f, 0.6f, 1.0f);
        
        HSVToColor(h, s, v, out r, out g, out b);
        return $"#{r:X2}{g:X2}{b:X2}";
    }

    private void ColorToHSV(byte r, byte g, byte b, out float h, out float s, out float v)
    {
        float fr = r / 255f, fg = g / 255f, fb = b / 255f;
        float max = Math.Max(fr, Math.Max(fg, fb));
        float min = Math.Min(fr, Math.Min(fg, fb));
        v = max;
        float delta = max - min;
        s = max == 0 ? 0 : delta / max;
        if (max == min) h = 0;
        else if (max == fr) h = (fg - fb) / delta + (fg < fb ? 6 : 0);
        else if (max == fg) h = (fb - fr) / delta + 2;
        else h = (fr - fg) / delta + 4;
        h /= 6;
    }

    private void HSVToColor(float h, float s, float v, out byte r, out byte g, out byte b)
    {
        int i = (int)(h * 6);
        float f = h * 6 - i;
        float p = v * (1 - s);
        float q = v * (1 - f * s);
        float t = v * (1 - (1 - f) * s);
        float fr = 0, fg = 0, fb = 0;
        switch (i % 6)
        {
            case 0: fr = v; fg = t; fb = p; break;
            case 1: fr = q; fg = v; fb = p; break;
            case 2: fr = p; fg = v; fb = t; break;
            case 3: fr = p; fg = q; fb = v; break;
            case 4: fr = t; fg = p; fb = v; break;
            case 5: fr = v; fg = p; fb = q; break;
        }
        r = (byte)(fr * 255);
        g = (byte)(fg * 255);
        b = (byte)(fb * 255);
    }

    private void UpdateTimelineProperties()
    {
        if (_currentSession == null) return;
        var timeline = _currentSession.GetTimelineProperties();
        if (timeline != null)
        {
            _dispatcherQueue.TryEnqueue(() => 
            {
                _playerState.Position = timeline.Position;
                _playerState.Duration = timeline.EndTime;
                _playerState.LastUpdatedTime = timeline.LastUpdatedTime;
            });
        }
    }

    private void UpdatePlaybackInfo()
    {
        if (_currentSession == null) return;
        var playbackInfo = _currentSession.GetPlaybackInfo();
        if (playbackInfo != null)
        {
            _dispatcherQueue.TryEnqueue(() => 
            {
                _playerState.IsPlaying = playbackInfo.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            });
        }
    }

    public void Dispose()
    {
        if (_currentSession != null)
        {
            _currentSession.MediaPropertiesChanged -= Session_MediaPropertiesChanged;
            _currentSession.TimelinePropertiesChanged -= Session_TimelinePropertiesChanged;
            _currentSession.PlaybackInfoChanged -= Session_PlaybackInfoChanged;
        }

        if (_sessionManager != null)
        {
            _sessionManager.SessionsChanged -= SessionManager_SessionsChanged;
        }
    }
}
