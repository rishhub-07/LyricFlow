using System;
using System.Collections.Generic;

namespace LyricFlow.Models;

public class LyricLine
{
    public TimeSpan StartTime { get; set; }
    public string Text { get; set; } = "";
    public List<LyricWord> Words { get; set; } = new();
}
