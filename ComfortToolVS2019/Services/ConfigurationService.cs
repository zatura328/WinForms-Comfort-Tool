using EnvDTE;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Newtonsoft.Json;
using WinForms_Comfort_Tool_Project.Models;
using Microsoft.VisualStudio.Shell;
using EnvDTE80;
using Task = System.Threading.Tasks.Task;

public sealed class ConfigurationService
{
    public ConfigurationService()
    {
        _configs = new Dictionary<string, PropertyCache>();
    }

    public static ConfigurationService Instance
    {
        get
        {
            if (_instance == null)
            {
                _instance = new ConfigurationService();
            }
            return _instance;
        }
    }

    private static ConfigurationService _instance;
    public DefaultConfig DefaultConfig;
    public string ConfigFolderName => "WinFormsComfortTool";
    public string ConfigFilepath;
    private string _configDirectory;
    private string _defaultConfigPath;
    private readonly string _defaultConfigFileName = "default.config.Json";
    private Dictionary<string, PropertyCache> _configs;

    public async Task LoadAsync()
    {
        await RefreshConfigPathAsync();

        if (ConfigFilepath != null && File.Exists(ConfigFilepath))
        {
            var json = await ReadAllTextAsync(ConfigFilepath);
            _configs = JsonConvert.DeserializeObject<Dictionary<string, PropertyCache>>(json) ?? new Dictionary<string, PropertyCache>();
        }

        if (_defaultConfigPath != null && File.Exists(_defaultConfigPath))
        {
            var json = await ReadAllTextAsync(_defaultConfigPath);
            Instance.DefaultConfig = JsonConvert.DeserializeObject<DefaultConfig>(json);
        }

        if (!File.Exists(ConfigFilepath))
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
        if (_configDirectory is null || ConfigFilepath is null || _defaultConfigPath is null)
        {
            return;
        }

        await RefreshConfigPathAsync();
        Directory.CreateDirectory(_configDirectory);
        var jsonFilesConfig = JsonConvert.SerializeObject(_configs);
        await WriteAllTextAsync(ConfigFilepath, jsonFilesConfig);
        var jsonDefaultConfig = JsonConvert.SerializeObject(Instance.DefaultConfig);
        await WriteAllTextAsync(_defaultConfigPath, jsonDefaultConfig);
    }

    public async Task<PropertyState> GetSelectedComponentPropertyStateAsync(ComponentInfo componentInfo)
    {
        var componentState = await GetOrCreateAsync(ConfigFilepath);
        if (componentInfo != null)
        {
            componentState.PropertyStates.TryGetValue(componentInfo.GetComponentName(), out var propertyState);
            return propertyState;
        }

        return null;
    }

    public async Task AddLastPropertyStateAsync(ComponentInfo componentInfo, PropertyState propertyState)
    {
        if (componentInfo == null)
        {
            return;
        }

        var componentState = await GetOrCreateAsync(ConfigFilepath);
        if (componentState.PropertyStates.Count > Instance.DefaultConfig.MaxSavedPropertyBuffer)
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

        using (var sourceStream = new FileStream(
            path,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            4096,
        true))

        using (var reader = new StreamReader(sourceStream, Encoding.UTF8))
        {
            return await reader.ReadToEndAsync();
        }
    }

    public async Task WriteAllTextAsync(string path, string content)
    {
        byte[] encodedText = Encoding.UTF8.GetBytes(content);

        using (var sourceStream = new FileStream(
            path,
            FileMode.Create,
            FileAccess.Write,
            FileShare.None,
            bufferSize: 4096,
            useAsync: true))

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

    private async Task RefreshConfigPathAsync()
    {
        var projectName = await GetProjectNameAsync();

        if (!string.IsNullOrEmpty(projectName))
        {
            _configDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), ConfigFolderName);
            string configFileName = BuildConfigFileName(projectName, _configDirectory);
            ConfigFilepath = Path.Combine(_configDirectory, configFileName);
            _defaultConfigPath = Path.Combine(_configDirectory, _defaultConfigFileName);
        }
    }

    private string BuildConfigFileName(string projectName, string configDirectory)
    {
        string[] folders = configDirectory.Split(new char[] { Path.DirectorySeparatorChar }, StringSplitOptions.RemoveEmptyEntries);
        StringBuilder suffix = new StringBuilder();

        foreach (string folder in folders)
        {
            string cleanFolder = Regex.Replace(folder, $"[{Regex.Escape(new string(Path.GetInvalidFileNameChars()))}]", string.Empty);

            if (cleanFolder.Length >= 2)
            {
                suffix.Append(cleanFolder.Substring(0, 2).ToUpperInvariant());
            }
            else
            {
                suffix.Append(cleanFolder.ToUpperInvariant());
            }
        }

        return $"PropertyWindowConfig_{projectName}_{suffix}.json";
    }

    private async Task<string> GetProjectNameAsync()
    {
        await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();
        DTE2 dte = await AsyncServiceProvider.GlobalProvider.GetServiceAsync(typeof(DTE)) as DTE2;
        string projectName = dte?.ActiveDocument?.ProjectItem?.ContainingProject?.Name;

        // Fallback : No active project
        Array activeProjects = dte?.ActiveSolutionProjects as Array;

        if (string.IsNullOrWhiteSpace(projectName)
            && activeProjects != null
            && activeProjects.Length > 0)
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