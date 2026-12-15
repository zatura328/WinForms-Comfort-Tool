using System;
using System.Collections.Generic;

namespace WinForms_Comfort_Tool_Project.Models
{
    [Serializable]
    public class PropertyState
    {
        public PropertyState(List<string> gridLabelPathNames, string propertyName)
        {
            GridLabelPathNames = gridLabelPathNames;
            PropertyName = propertyName;
        }

        public List<string> GridLabelPathNames { get; set; }
        public string PropertyName { get; set; }
        public bool Expanded { get; set; }
        public DateTime LastSelectedCaptionTime { get; set; }
    }
}