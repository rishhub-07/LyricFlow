#nullable disable
using System;
using System.IO;
using System.Text.Json;
using LyricFlow.Models;

namespace LyricFlow.Services;

public class SettingsService
{
    private static SettingsService _instance;
    public static SettingsService Instance => _instance ??= new SettingsService();

    private readonly string _settingsFilePath;
    private FileSystemWatcher _watcher;

    public AppSettings CurrentSettings { get; private set; }
    public event EventHandler SettingsChanged;

    private SettingsService()
    {
        var appDataFolder = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var appFolder = Path.Combine(appDataFolder, "LyricFlow");
        Directory.CreateDirectory(appFolder);
        _settingsFilePath = Path.Combine(appFolder, "settings.json");

        LoadSettings();
        
        _watcher = new FileSystemWatcher(appFolder, "settings.json");
        _watcher.NotifyFilter = NotifyFilters.LastWrite;
        _watcher.Changed += (s, e) => 
        {
            System.Threading.Thread.Sleep(100); // Give file a moment to be unlocked by the writer
            LoadSettings();
            SettingsChanged?.Invoke(this, EventArgs.Empty);
        };
        _watcher.EnableRaisingEvents = true;
    }

    public void LoadSettings()
    {
        if (File.Exists(_settingsFilePath))
        {
            try
            {
                var json = File.ReadAllText(_settingsFilePath);
                CurrentSettings = JsonSerializer.Deserialize<AppSettings>(json) ?? new AppSettings();
            }
            catch
            {
                CurrentSettings = new AppSettings();
            }
        }
        else
        {
            CurrentSettings = new AppSettings();
        }
    }

    public void SaveSettings()
    {
        try
        {
            if (_watcher != null) _watcher.EnableRaisingEvents = false;
            var json = JsonSerializer.Serialize(CurrentSettings, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(_settingsFilePath, json);
            SettingsChanged?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Error saving settings: {ex.Message}");
        }
        finally
        {
            if (_watcher != null) _watcher.EnableRaisingEvents = true;
        }
    }
}
