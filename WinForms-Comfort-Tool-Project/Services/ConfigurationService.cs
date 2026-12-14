using EnvDTE;
using EnvDTE80;
using Microsoft.VisualStudio.Shell;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using WinForms_Comfort_Tool_Project.Models;

public sealed class ConfigurationService
{
    public static ConfigurationService Instance { get; } = new();
    public DefaultConfig? DefaultConfig;
    public string ConfigFolderName => "WinFormsComfortTool";
    public string? ConfigFilePath;
    private string? _configDirectory;
    private string? _defaultConfigPath;
    private readonly string _defaultConfigFileName = "default.config.Json";
    private Dictionary<string, PropertyCache> _configs = new();

    public async Task LoadAsync()
    {
        await RefreshConfigPathAsync();

        if (ConfigFilePath != null && File.Exists(ConfigFilePath))
        {
            var json = await ReadAllTextAsync(ConfigFilePath);
            _configs = JsonSerializer.Deserialize<Dictionary<string, PropertyCache>>(json, _jsonOptions) ?? new Dictionary<string, PropertyCache>();
        }

        if (_defaultConfigPath != null && File.Exists(_defaultConfigPath))
        {
            var json = await ReadAllTextAsync(_defaultConfigPath);
            Instance.DefaultConfig = JsonSerializer.Deserialize<DefaultConfig>(json, _jsonOptions);
        }

        if (!File.Exists(ConfigFilePath))
        {
            _configs = new Dictionary<string, PropertyCache>();
        }

        if (!File.Exists(_defaultConfigPath))
        {
            Instance.DefaultConfig = new DefaultConfig();
        }
    }

    public async Task SaveToDiskAsync()
    {
        if (_configDirectory is null || ConfigFilePath is null || _defaultConfigPath is null)
        {
            return;
        }

        await RefreshConfigPathAsync();
        Directory.CreateDirectory(_configDirectory!);
        var jsonFilesConfig = JsonSerializer.Serialize(_configs, _jsonOptions);
        await WriteAllTextAsync(ConfigFilePath!, jsonFilesConfig);
        var jsonDefaultConfig = JsonSerializer.Serialize(Instance.DefaultConfig, _jsonOptions);
        await WriteAllTextAsync(_defaultConfigPath!, jsonDefaultConfig);
    }

    public async Task<PropertyState?> GetSelectedComponentPropertyStateAsync(ComponentInfo? componentInfo)
    {
        var componentState = await GetOrCreateAsync(ConfigFilePath!);
        if (componentInfo != null)
        {
            componentState.PropertyStates.TryGetValue(componentInfo.GetComponentName(), out var propertyState);
            return propertyState;
        }

        return null;
    }

    public async Task AddLastPropertyStateAsync(ComponentInfo? componentInfo, PropertyState propertyState)
    {
        if (componentInfo == null)
        {
            return;
        }

        var componentState = await GetOrCreateAsync(ConfigFilePath!);
        if (componentState.PropertyStates.Count > Instance.DefaultConfig!.MaxSavedPropertyBuffer)
        {
            RemoveOldestPropertySaved(componentState);
        }

        componentState.PropertyStates[componentInfo.GetComponentName()] = propertyState;
    }

    public async Task<PropertyCache> GetOrCreateAsync(string fileName)
    {
        await RefreshConfigPathAsync();
        if (!_configs.TryGetValue(fileName, out var config))
        {
            config = new PropertyCache();
            _configs[fileName] = config;
        }

        return config;
    }

    public async Task<string> ReadAllTextAsync(string path)
    {
        using var sourceStream = new FileStream(
            path,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            bufferSize: 4096,
            useAsync: true);

        using var reader = new StreamReader(sourceStream, Encoding.UTF8);

        return await reader.ReadToEndAsync();
    }

    public async Task WriteAllTextAsync(string path, string content)
    {
        byte[] encodedText = Encoding.UTF8.GetBytes(content);

        using var sourceStream = new FileStream(
            path,
            FileMode.Create,
            FileAccess.Write,
            FileShare.None,
            bufferSize: 4096,
            useAsync: true);

        await sourceStream.WriteAsync(encodedText, 0, encodedText.Length);
    }

    private void RemoveOldestPropertySaved(PropertyCache componentState)
    {
        var farestProp = componentState.PropertyStates.OrderBy(c => c.Value.LastSelectedCaptionTime).FirstOrDefault();

        if (farestProp.Key != null)
        {
            componentState.PropertyStates.Remove(farestProp.Key);
        }
    }

    private readonly JsonSerializerOptions _jsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
        PropertyNameCaseInsensitive = true
    };

    private async Task RefreshConfigPathAsync()
    {
        var projectName = await GetProjectNameAsync();

        if (!string.IsNullOrEmpty(projectName))
        {
            string configFileName = new StringBuilder().Append("PropertyWindowConfig_").Append(projectName).Append(".json").ToString();
            _configDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), ConfigFolderName);
            ConfigFilePath = Path.Combine(_configDirectory, configFileName);
            _defaultConfigPath = Path.Combine(_configDirectory, _defaultConfigFileName);
        }
    }

    private async Task<string> GetProjectNameAsync()
    {
        await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();
        DTE2? dte = await AsyncServiceProvider.GlobalProvider.GetServiceAsync(typeof(DTE)) as DTE2;
        string? projectName = dte?.ActiveDocument?.ProjectItem?.ContainingProject?.Name;

        // Fallback : No active project
        if (string.IsNullOrWhiteSpace(projectName) && dte?.ActiveSolutionProjects is Array { Length: > 0 } activeProjects)
        {
            projectName = (activeProjects.GetValue(0) as Project)?.Name;
        }

        if (string.IsNullOrWhiteSpace(projectName))
        {
            return string.Empty;
        }

        // clear bad chars
        foreach (char c in Path.GetInvalidFileNameChars())
        {
            projectName = projectName?.Replace(c, '_');
        }

        return projectName ?? string.Empty;
    }
}