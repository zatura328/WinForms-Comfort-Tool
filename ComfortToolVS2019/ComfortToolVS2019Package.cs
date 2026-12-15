using EnvDTE;
using EnvDTE80;
using Microsoft.VisualStudio;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Shell.Interop;
using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using WinForms_Comfort_Tool_Project.Models;
using WinForms_Comfort_Tool_Project.Services;
using Task = System.Threading.Tasks.Task;
using Window = EnvDTE.Window;

namespace ComfortToolVS2019
{
    /// <summary>
    /// This is the class that implements the package exposed by this assembly.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The minimum requirement for a class to be considered a valid package for Visual Studio
    /// is to implement the IVsPackage interface and register itself with the shell.
    /// This package uses the helper classes defined inside the Managed Package Framework (MPF)
    /// to do it: it derives from the Package class that provides the implementation of the
    /// IVsPackage interface and uses the registration attributes defined in the framework to
    /// register itself and its components with the shell. These attributes tell the pkgdef creation
    /// utility what data to put into .pkgdef file.
    /// </para>
    /// <para>
    /// To get loaded into VS, the package must be referred by &lt;Asset Type="Microsoft.VisualStudio.VsPackage" ...&gt; in .vsixmanifest file.
    /// </para>
    /// </remarks>
    // Winform dont have async Task return theses warn are disabled
    // ReSharper disable AsyncVoidEventHandlerMethod
#pragma warning disable VSTHRD100

    namespace WinForms_Comfort_Tool_Project
    {

        [PackageRegistration(UseManagedResourcesOnly = true, AllowsBackgroundLoading = true)]
        [Guid(ComfortToolVS2019Package.PackageGuidString)]
        [ProvideAutoLoad(VSConstants.UICONTEXT.NoSolution_string, PackageAutoLoadFlags.BackgroundLoad)]

        // load event when solution is opened
        [ProvideAutoLoad(VSConstants.UICONTEXT.SolutionExists_string, PackageAutoLoadFlags.BackgroundLoad)]
        public sealed class ComfortToolVS2019Package : AsyncPackage
        {
            /// <summary>
            /// ComfortToolVS2019Package GUID string.
            /// </summary>
            public const string PackageGuidString = "79ec4ac6-6f3b-44e2-a65b-1f4ff0f9dbf1";

            private DTE2 _dte;
            private WindowEvents _windowEvents;
            private DTEEvents _dteEvents;
            private SolutionEvents _solutionEvents;
            private string _lastProjectName;
            private string _lastDesignerFocusWindow;
            private bool _isSubscribed;
            private string _lastHookedWindowCaption;
            private DateTime _lastHookTime;

            protected override async Task InitializeAsync(CancellationToken cancellationToken, IProgress<ServiceProgressData> progress)
            {
                await JoinableTaskFactory.SwitchToMainThreadAsync(cancellationToken);
                _dte = await GetServiceAsync(typeof(DTE)) as DTE2;
                if (_dte != null)
                {
                    _windowEvents = _dte.Events.WindowEvents;
                    _dteEvents = _dte.Events.DTEEvents;
                    _solutionEvents = _dte.Events.SolutionEvents;
                    _solutionEvents.Opened += SolutionEvents_Opened;

                    _windowEvents.WindowActivated += OnWindowActivated;
                    _dteEvents.OnBeginShutdown += DTEEvents_OnBeginShutdown;
                    _solutionEvents.BeforeClosing += SolutionEvents_BeforeClosing;

                    if (_dte.Solution.IsOpen)
                    {
                        var currentProjectName = _dte.Solution.Projects.Cast<Project>().FirstOrDefault()?.Name;
                        await LoadConfigurationServiceAsync(currentProjectName);
                        await SubscribeSolutionAsync();
                    }
                }
            }

            private async void OnPropertyGridFirstLoad(bool firstLoad)
            {
                if (!firstLoad || ConfigurationService.Instance.DefaultConfig == null)
                {
                    return;
                }

                // First load we need to make sure the propertyGrid and item are loaded.
                // we can't catch an event on an object that is not created yet.
                for (int i = 0; i < 50; i++)
                {
                    await Task.Delay(ConfigurationService.Instance.DefaultConfig.GetVsProcessDelay);
                    var propertyGrid = await PropertyGridService.Instance.GetVsPropertyGridAsync();
                    if (propertyGrid != null && propertyGrid.SelectedGridItem != null)
                    {
                        //Text event must be completely set
                        await Task.Delay(ConfigurationService.Instance.DefaultConfig.GetVsProcessDelay);
                        break;
                    }
                }

                var selectedState = await ConfigurationService.Instance.GetSelectedComponentPropertyStateAsync(DesignerSelectionTracker.Instance.GetSelectedComponentInfo());

                if (selectedState != null)
                {
                    await PropertyGridService.Instance.SetPropertyGridItemAsync(selectedState);
                }
            }

            private async void OnPropertyCaptionChanged(PropertyState propertyState)
            {
                await ConfigurationService.Instance.AddLastPropertyStateAsync(DesignerSelectionTracker.Instance.GetSelectedComponentInfo(), propertyState);
            }

            private async void DesignerSelectedComponentChanged(ComponentInfo componentInfo)
            {
                var selectedState = await ConfigurationService.Instance.GetSelectedComponentPropertyStateAsync(componentInfo);
                if (selectedState != null)
                {
                    await PropertyGridService.Instance.SelectPropertyOnInvalidatedAsync(selectedState);
                }
            }

            private async void OnWindowActivated(Window currentWindow, Window lastFocusWindow)
            {
                await JoinableTaskFactory.SwitchToMainThreadAsync();

                if (_lastHookedWindowCaption == currentWindow.Caption && DateTime.UtcNow - _lastHookTime < TimeSpan.FromMilliseconds(300))
                {
                    return;
                }

                _lastHookedWindowCaption = currentWindow.Caption;
                _lastHookTime = DateTime.UtcNow;

                if (!IsActiveFormDesigner(currentWindow))
                {
                    return;
                }

                string currentProjectName = currentWindow.Document?.ProjectItem?.ContainingProject?.Name;
                await LoadConfigurationServiceAsync(currentProjectName);
                PropertyGrid propertyGrid = await PropertyGridService.Instance.GetVsPropertyGridAsync();
                await ValidateNewWindowLoadAsync(currentWindow, propertyGrid);

                // We init again PropertyGrid In case this it's closed an open later
                await PropertyGridService.Instance.InitializePropertyGridAsync(this);
                await DesignerSelectionTracker.Instance.WindowActivatedAsync(currentWindow, lastFocusWindow);
            }

            private async void SolutionEvents_Opened()
            {
                await SubscribeSolutionAsync();
            }

            private async Task SubscribeSolutionAsync()
            {
                if (_isSubscribed)
                {
                    return;
                }

                _isSubscribed = true;
                await JoinableTaskFactory.SwitchToMainThreadAsync();
                await ConfigurationService.Instance.LoadAsync();
                PropertyGridService.Instance.FirstLoad += OnPropertyGridFirstLoad;
                DesignerSelectionTracker.Instance.SelectedComponentChanged += DesignerSelectedComponentChanged;
                PropertyGridService.Instance.CaptionChanged += OnPropertyCaptionChanged;
            }

            private async Task UnsubscribeSolutionAsync()
            {
                if (!_isSubscribed)
                {
                    return;
                }

                _isSubscribed = false;
                await ConfigurationService.Instance.SaveToDiskAsync();
                _lastProjectName = null;
                PropertyGridService.Instance.FirstLoad -= OnPropertyGridFirstLoad;
                DesignerSelectionTracker.Instance.SelectedComponentChanged -= DesignerSelectedComponentChanged;
                PropertyGridService.Instance.CaptionChanged -= OnPropertyCaptionChanged;
            }

            private async Task ValidateNewWindowLoadAsync(Window currentWindow, PropertyGrid propertyGrid)
            {
                var selectedState = await ConfigurationService.Instance.GetSelectedComponentPropertyStateAsync(DesignerSelectionTracker.Instance.GetSelectedComponentInfo());

                if (propertyGrid == null ||
                    propertyGrid.SelectedGridItem == null ||
                    currentWindow?.Caption != _lastDesignerFocusWindow ||
                    selectedState == null ||
                    selectedState.PropertyName != propertyGrid.SelectedGridItem.Label)
                {
                    OnPropertyGridFirstLoad(true);
                    _lastDesignerFocusWindow = currentWindow?.Caption;
                }
            }

            private async Task LoadConfigurationServiceAsync(string currentProjectName)
            {
                if (!string.IsNullOrEmpty(currentProjectName) && !string.Equals(_lastProjectName, currentProjectName, StringComparison.OrdinalIgnoreCase))
                {
                    if (!string.IsNullOrEmpty(_lastProjectName))
                    {
                        await ConfigurationService.Instance.SaveToDiskAsync();
                    }

                    _lastProjectName = currentProjectName;
                    await ConfigurationService.Instance.LoadAsync();
                }
            }

            private void SolutionEvents_BeforeClosing()
            {
                JoinableTaskFactory.Run(async () => { await UnsubscribeSolutionAsync(); });
            }

            private void DTEEvents_OnBeginShutdown()
            {
                JoinableTaskFactory.Run(async () => { await UnsubscribeSolutionAsync(); });
            }

            private bool IsActiveFormDesigner(Window window)
            {
                ThreadHelper.ThrowIfNotOnUIThread();

                string fullName = window?.Document?.FullName;
                if (string.IsNullOrEmpty(fullName))
                {
                    return false;
                }

                // Exclude Wpf XAML 
                string ext = Path.GetExtension(fullName);
                if (string.Equals(ext, ".xaml", StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }

                Guid designerViewGuid = VSConstants.LOGVIEWID.Designer_guid;

                return VsShellUtilities.IsDocumentOpen(ServiceProvider.GlobalProvider, window?.Document?.FullName, designerViewGuid, out _, out _, out IVsWindowFrame windowFrame) && windowFrame != null;
            }
        }
    }
}
