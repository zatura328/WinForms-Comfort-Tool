using Microsoft.VisualStudio.Shell;
using System;
using System.ComponentModel;
using System.ComponentModel.Design;
using System.Threading.Tasks;
using WinForms_Comfort_Tool_Project.Models;
using Task = System.Threading.Tasks.Task;

namespace WinForms_Comfort_Tool_Project.Services
{


    // Winform dont have async Task return theses warn are disabled
    // ReSharper disable AsyncVoidEventHandlerMethod
#pragma warning disable VSTHRD100
    public class DesignerSelectionTracker
    {

        public event Action<ComponentInfo> SelectedComponentChanged;
        public static DesignerSelectionTracker Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = new DesignerSelectionTracker();
                }
                return _instance;
            }
        }
        private static DesignerSelectionTracker _instance { get; set; }
        private const string Unknown = "Unknown Object";
        private ISelectionService _selectionService;
        private IDesignerHost _designerHost;
        public string FocusWindowCaption { get; set; }

        public void SendSelectedComponentChange()
        {
            var componentInfo = GetSelectedComponentInfo();
            if (componentInfo != null)
            {
                SelectedComponentChanged?.Invoke(componentInfo);
            }
        }

        public ComponentInfo GetSelectedComponentInfo()
        {
            string componentName = GetSelectedComponentName();
            if (!string.IsNullOrEmpty(componentName) && componentName != Unknown && FocusWindowCaption != null)
            {
                return new ComponentInfo(FocusWindowCaption, componentName);
            }

            return null;
        }

        public string GetSelectedComponentName()
        {
            object selectedObject = _selectionService?.PrimarySelection;

            if (selectedObject != null)
            {
                string componentName = Unknown;

                if (selectedObject is IComponent component && component.Site != null)
                {
                    componentName = component.Site.Name;
                }
                else
                {
                    var typeName = TypeDescriptor.GetComponentName(selectedObject);
                    componentName = typeName ?? componentName;
                }

                if (!string.IsNullOrEmpty(componentName) && componentName != Unknown)
                {
                    return componentName;
                }

            }

            return null;
        }

        public async Task WindowActivatedAsync(EnvDTE.Window focusWindow, EnvDTE.Window lostFocus)
        {
            await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();
            if (focusWindow.Object is IDesignerHost host)
            {
                HookSelectionService(host);
                if (FocusWindowCaption == null || FocusWindowCaption == focusWindow.Caption)
                {
                    SendSelectedComponentChange();
                }
            }
            else
            {
                UnhookSelectionService();
            }
            FocusWindowCaption = focusWindow.Caption;

        }

        private void HookSelectionService(IDesignerHost host)
        {

            // Already subscribed
            if (_designerHost == host)
            {
                return;
            }

            UnhookSelectionService();
            _designerHost = host;
            _selectionService = _designerHost.GetService(typeof(ISelectionService)) as ISelectionService;

            if (_selectionService != null)
            {
                _selectionService.SelectionChanged += OnSelectionChanged;
            }
        }

        private void UnhookSelectionService()
        {
            if (_selectionService != null)
            {
                _selectionService.SelectionChanged -= OnSelectionChanged;
                _selectionService = null;
            }
            _designerHost = null;
        }

        private void OnSelectionChanged(object sender, EventArgs e)
        {
            ThreadHelper.ThrowIfNotOnUIThread();

            if (_selectionService == null)
            {
                return;
            }

            // PrimarySelection last clicked control
            SendSelectedComponentChange();
        }
    }
}