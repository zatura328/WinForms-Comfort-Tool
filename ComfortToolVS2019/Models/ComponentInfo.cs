namespace WinForms_Comfort_Tool_Project.Models
{
    public class ComponentInfo
    {
        public ComponentInfo(string parentWindow, string componentName)
        {
            ComponentName = componentName;
            ParentWindow = parentWindow;
        }
        public string ComponentName { get; set; }
        public string ParentWindow { get; set; }
        public string GetComponentName() => $"{ParentWindow}_{ComponentName}";
    }
}