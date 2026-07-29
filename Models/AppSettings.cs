using System;

namespace LyricFlow.Models;

public class AppSettings
{
    public double FontSize { get; set; } = 72;
    public string GlowColor { get; set; } = "#FF00FF"; // Default Neon Purple
    public bool EnableOuterGlow { get; set; } = true;
    public string VerticalPosition { get; set; } = "Top"; // Top, Center, Bottom
}
