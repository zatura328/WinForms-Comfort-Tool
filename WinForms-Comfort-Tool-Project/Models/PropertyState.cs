using System;
using System.Collections.Generic;

namespace WinForms_Comfort_Tool_Project.Models;

[Serializable]
public class PropertyState(List<string> gridLabelPathNames, string propertyName)
{
    public List<string> GridLabelPathNames { get; set; } = gridLabelPathNames;
    public string PropertyName { get; set; } = propertyName;
    public bool Expanded { get; set; }
    public DateTime LastSelectedCaptionTime { get; set; }
}