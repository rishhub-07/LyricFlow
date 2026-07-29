using System.Collections.Generic;

namespace LyricFlow.Models;

public class LyricsData
{
    public string TrackName { get; set; } = "";
    public string ArtistName { get; set; } = "";
    public List<LyricLine> Lines { get; set; } = new();
    public bool IsSynchronized => Lines.Count > 0;
}
