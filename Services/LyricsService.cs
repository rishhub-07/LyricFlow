using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using LyricFlow.Models;
using System.Text.RegularExpressions;

namespace LyricFlow.Services;

public class LyricsService
{
    private static readonly HttpClient _httpClient = CreateHttpClient();
    private static readonly Regex _lineRegex = new(@"^\[(\d{2}):(\d{2})\.(\d{2,3})\](.*)$", RegexOptions.Compiled);
    private static readonly Regex _wordRegex = new(@"<(\d{2}):(\d{2})\.(\d{2,3})>([^<]*)", RegexOptions.Compiled);

    private static HttpClient CreateHttpClient()
    {
        var client = new HttpClient();
        client.DefaultRequestHeaders.Add("User-Agent", "LyricFlow/1.0 (Windows Desktop App)");
        return client;
    }

    public async Task<LyricsData?> FetchLyricsAsync(string title, string artist)
    {
        if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(artist))
            return null;

        try
        {
            // Try /api/get first
            string url = $"https://lrclib.net/api/get?track_name={Uri.EscapeDataString(title)}&artist_name={Uri.EscapeDataString(artist)}";
            var response = await _httpClient.GetAsync(url);
            
            if (response.IsSuccessStatusCode)
            {
                var json = await response.Content.ReadAsStringAsync();
                var result = ParseLrcLibResponse(json, title, artist);
                if (result != null && result.IsSynchronized)
                    return result;
            }

            // Fallback to /api/search
            url = $"https://lrclib.net/api/search?track_name={Uri.EscapeDataString(title)}&artist_name={Uri.EscapeDataString(artist)}";
            response = await _httpClient.GetAsync(url);
            
            if (response.IsSuccessStatusCode)
            {
                var json = await response.Content.ReadAsStringAsync();
                using var document = JsonDocument.Parse(json);
                if (document.RootElement.ValueKind == JsonValueKind.Array && document.RootElement.GetArrayLength() > 0)
                {
                    foreach (var element in document.RootElement.EnumerateArray())
                    {
                        if (element.TryGetProperty("syncedLyrics", out var syncedLyricsProp) && 
                            syncedLyricsProp.ValueKind == JsonValueKind.String)
                        {
                            var syncedLyrics = syncedLyricsProp.GetString();
                            if (!string.IsNullOrWhiteSpace(syncedLyrics))
                            {
                                return ParseLrcContent(syncedLyrics, title, artist);
                            }
                        }
                    }
                }
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Error fetching lyrics: {ex.Message}");
        }

        return null;
    }

    private LyricsData? ParseLrcLibResponse(string json, string title, string artist)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.TryGetProperty("syncedLyrics", out var syncedLyricsProp) && 
                syncedLyricsProp.ValueKind == JsonValueKind.String)
            {
                var syncedLyrics = syncedLyricsProp.GetString();
                if (!string.IsNullOrWhiteSpace(syncedLyrics))
                {
                    return ParseLrcContent(syncedLyrics, title, artist);
                }
            }
        }
        catch
        {
        }
        return null;
    }

    private LyricsData ParseLrcContent(string lrcContent, string title, string artist)
    {
        var lyricsData = new LyricsData { TrackName = title, ArtistName = artist };
        var lines = lrcContent.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);

        foreach (var line in lines)
        {
            var match = _lineRegex.Match(line);
            if (match.Success)
            {
                var timeSpan = ParseTime(match.Groups[1].Value, match.Groups[2].Value, match.Groups[3].Value);
                string text = match.Groups[4].Value.Trim();
                
                var lyricLine = new LyricLine { StartTime = timeSpan, Text = text };

                // Parse words if they exist (Enhanced LRC)
                var wordMatches = _wordRegex.Matches(match.Groups[4].Value);
                if (wordMatches.Count > 0)
                {
                    lyricLine.Text = ""; // Rebuild clean text without tags
                    foreach (Match wMatch in wordMatches)
                    {
                        var wordTime = ParseTime(wMatch.Groups[1].Value, wMatch.Groups[2].Value, wMatch.Groups[3].Value);
                        var wordText = wMatch.Groups[4].Value;
                        lyricLine.Text += wordText;
                        lyricLine.Words.Add(new LyricWord { StartTime = wordTime, Text = wordText });
                    }
                    lyricLine.Text = lyricLine.Text.Trim();
                }

                lyricsData.Lines.Add(lyricLine);
            }
        }

        return lyricsData;
    }

    private TimeSpan ParseTime(string m, string s, string msString)
    {
        int minutes = int.Parse(m);
        int seconds = int.Parse(s);
        int milliseconds = int.Parse(msString);
        if (msString.Length == 2) milliseconds *= 10;
        return new TimeSpan(0, 0, minutes, seconds, milliseconds);
    }
}
