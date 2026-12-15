using System.Collections.Generic;

namespace WinForms_Comfort_Tool_Project.Models
{
    public class PropertyCache
    {
        public PropertyCache()
        {
            PropertyStates = new Dictionary<string, PropertyState>();
        }
        public Dictionary<string, PropertyState> PropertyStates { get; set; }
    }
}