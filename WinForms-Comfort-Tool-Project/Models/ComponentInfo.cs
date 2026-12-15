namespace WinForms_Comfort_Tool_Project.Models;

public class ComponentInfo(string parentWindow, string componentName)
{
    public string ComponentName { get; set; } = componentName;
    public string ParentWindow { get; set; } = parentWindow;
    public string GetComponentName() => $"{ParentWindow}_{ComponentName}";
}