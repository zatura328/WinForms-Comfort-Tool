using Microsoft.VisualStudio.Shell;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using WinForms_Comfort_Tool_Project.Models;
using Task = System.Threading.Tasks.Task;

// Winform dont have async Task return theses warn are disabled
// ReSharper disable AsyncVoidEventHandlerMethod
#pragma warning disable VSTHRD100

namespace WinForms_Comfort_Tool_Project.Services
{

    public class PropertyGridService
    {
        public event Action<PropertyState> CaptionChanged = null;
        public event Action<bool> FirstLoad = null;
        public bool IsFirstLoad = true;
        public static PropertyGridService Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = new PropertyGridService();
                }
                return _instance;
            }
        }

        private static PropertyGridService _instance;
        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);
        private PropertyGridHook _hook;
        private InvalidateEventHandler _firstInvalidationHandler;


        [DllImport("user32.dll")]
        private static extern bool EnumChildWindows(IntPtr hwndParent, EnumWindowsProc lpEnumFunc, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool EnumThreadWindows(int dwThreadId, EnumWindowsProc lpEnumFunc, IntPtr lParam);

        public async Task InitializePropertyGridAsync(AsyncPackage package)
        {

            var realPropertyGrid = await TryGetVsPropertyGridAsync();

            if (realPropertyGrid == null)
            {
                return;
            }

            AttachToPropertyGrid(realPropertyGrid);
            Control propertyGridView = realPropertyGrid.Controls.Cast<Control>().FirstOrDefault(c => c.GetType().FullName == "System.Windows.Forms.PropertyGridInternal.PropertyGridView");

            if (propertyGridView != null)
            {
                await InitializePropertyGridHookAsync();
                SetRowPropertieNameWidth(propertyGridView);
            }
        }

        public async Task InitializePropertyGridHookAsync()
        {
            var realPropertyGrid = await GetVsPropertyGridAsync();

            Control propertyGridView = realPropertyGrid?.Controls.Cast<Control>().FirstOrDefault(c => c.GetType().FullName == "System.Windows.Forms.PropertyGridInternal.PropertyGridView");

            if (propertyGridView == null)
            {
                return;
            }

            if (Instance.IsFirstLoad)
            {
                if (_firstInvalidationHandler == null)
                {
                    _firstInvalidationHandler = FirstInvalidation();
                }

                propertyGridView.Invalidated += _firstInvalidationHandler;
            }

            CreatePropertyGridResizeHook(propertyGridView);
            SetRowPropertieNameWidth(propertyGridView);
        }

        public void ResetFirstInvalidation(PropertyGrid propertyGrid)
        {
            if (_firstInvalidationHandler != null)
            {
                propertyGrid.Invalidated -= _firstInvalidationHandler;
            }
        }

        private InvalidateEventHandler FirstInvalidation()
        {
            if (Instance.IsFirstLoad)
            {
                return OnFirstInvalidation;
            }

            return null;
        }

        private void OnFirstInvalidation(object sender, InvalidateEventArgs e)
        {
            FirstLoad?.Invoke(Instance.IsFirstLoad);
            Instance.IsFirstLoad = false;
        }

        public async Task<PropertyGrid> GetVsPropertyGridAsync()
        {
            await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();

            // get the PropertyGrid control from the main thread
            PropertyGrid foundGrid = null;

            //Pragma because Obsolete GetCurrentThreadId needed for win32 grid reach
#pragma warning disable CS0618
            int mainThreadId = AppDomain.GetCurrentThreadId();
#pragma warning restore CS0618

            EnumThreadWindows(mainThreadId, (topHwnd, parentEvent) =>
            {
                EnumChildWindows(topHwnd, (childHwnd, innerEvent) =>
                {
                    Control ctrl = Control.FromHandle(childHwnd);
                    if (ctrl is PropertyGrid pg)
                    {
                        foundGrid = pg;
                        return false;
                    }
                    return true;
                }, IntPtr.Zero);

                return foundGrid == null;
            }, IntPtr.Zero);

            return foundGrid;
        }

        // This method only execute on property changed by VS with text event.
        public async Task SelectPropertyOnInvalidatedAsync(PropertyState propertyState)
        {
            PropertyGrid propertyGrid = await TryGetVsPropertyGridAsync();

            if (propertyGrid == null)
            {
                return;
            }

            if (!Instance.IsFirstLoad)
            {
                ResetFirstInvalidation(propertyGrid);
            }

            propertyGrid.Invalidated += OnInvalidated;
            return;

            async void OnInvalidated(object sender, InvalidateEventArgs e)
            {
                await OnPropertyGridInvalidatedAsync(propertyState);
                propertyGrid.Invalidated -= OnInvalidated;
            }
        }

        public async Task SetPropertyGridItemAsync(PropertyState propertyState)
        {
            PropertyGrid propertyGrid = await TryGetVsPropertyGridAsync();
            if (propertyGrid != null)
            {
                SetGridItem(propertyState, propertyGrid);
            }
        }

        private void CreatePropertyGridResizeHook(Control propertyGridView)
        {
            if (_hook != null)
            {
                _hook.ReleaseHandle();
                _hook = null;
            }

            _hook = new PropertyGridHook(
                propertyGridView.Handle,
                () =>
                {
                    SaveCurrentWidth(propertyGridView);
                });
        }

        private void SaveCurrentWidth(Control propertyGridView)
        {
            Type gridViewType = propertyGridView.GetType();
            PropertyInfo labelWidthProp = gridViewType.GetProperty("InternalLabelWidth", BindingFlags.NonPublic | BindingFlags.Instance);

            if (labelWidthProp != null)
            {
                ConfigurationService.Instance.DefaultConfig.PropertiesGridDefaultPropertyNameWidth = int.Parse(labelWidthProp.GetValue(propertyGridView).ToString());
            }
        }

        private async Task<PropertyGrid> TryGetVsPropertyGridAsync()
        {
            await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();

            for (int i = 0; i < 50; i++)
            {
                var realPropertyGrid = await GetVsPropertyGridAsync();

                if (realPropertyGrid != null && realPropertyGrid.SelectedGridItem != null )
                    return realPropertyGrid;

                await Task.Delay((int)ConfigurationService.Instance.DefaultConfig?.GetVsProcessDelay);
            }

            return null;
        }

        private void AttachToPropertyGrid(PropertyGrid propertyGrid)
        {
            propertyGrid.SelectedGridItemChanged -= OnSelectedGridItemChanged;
            propertyGrid.SelectedGridItemChanged += OnSelectedGridItemChanged;
        }

        private async void OnSelectedGridItemChanged(object sender, SelectedGridItemChangedEventArgs e)
        {
            PropertyState selectedComponentPropertyState = await ConfigurationService.Instance.GetSelectedComponentPropertyStateAsync(DesignerSelectionTracker.Instance.GetSelectedComponentInfo());

            if (ShouldSkipSelectionChanged(e, selectedComponentPropertyState))
            {
                return;
            }

            if (e.NewSelection != null && !string.IsNullOrEmpty(e.NewSelection.Label))
            {
                var gridLabelPathName = CreateParentPath(e.NewSelection);

                var propertyState = new PropertyState(gridLabelPathName, e.NewSelection.Label)
                {
                    Expanded = e.NewSelection.Expanded,
                    LastSelectedCaptionTime = DateTime.Now
                };
                CaptionChanged?.Invoke(propertyState);
            }
        }

        private bool ShouldSkipSelectionChanged(SelectedGridItemChangedEventArgs e, PropertyState selectedComponentPropertyState)
        {
            if (e.OldSelection != null)
            {
                return false;
            }

            // State is the same no event
            bool isDifferentSelection = selectedComponentPropertyState == null || selectedComponentPropertyState.PropertyName != e.NewSelection.Label;

            if (isDifferentSelection)
            {
                return true;
            }

            return false;
        }

        private List<string> CreateParentPath(GridItem selectedItem)
        {
            List<string> path = new List<string>();

            GridItem current = selectedItem;

            while (current != null)
            {
                if (!string.IsNullOrWhiteSpace(current.Label))
                {
                    path.Insert(0, current.Label);
                }

                current = current.Parent;
            }

            return path;
        }

        private void SetGridItem(PropertyState propertyState, PropertyGrid propertyGrid)
        {
            if (propertyGrid.SelectedGridItem is null || propertyState.GridLabelPathNames.Count == 0)
            {
                return;
            }

            GridItem root = propertyGrid.SelectedGridItem.Parent;
            if (root is null)
            {
                return;
            }

            while (root.Parent != null)
            {
                root = root.Parent;
            }

            var current = root;

            foreach (var label in propertyState.GridLabelPathNames)
            {
                current = FindGridItemByLabel(current, label);

                if (current == null)
                {
                    break;
                }

                if (current.Expandable)
                {
                    current.Expanded = true;
                }
            }

            GridItem nearestParentGridItem = GetNearestParentGridItem(root, propertyState);

            if (nearestParentGridItem == null)
            {
                return;
            }

            if (nearestParentGridItem.Expandable)
            {
                nearestParentGridItem.Expanded = true;
            }

            var selectedChildProperty = FindGridItemByLabel(nearestParentGridItem, propertyState.PropertyName);
            if (selectedChildProperty is null)
            {
                return;
            }

            selectedChildProperty.Select();
            if (selectedChildProperty.Expandable)
            {
                selectedChildProperty.Expanded = propertyState.Expanded;
            }
        }

        private GridItem GetNearestParentGridItem(GridItem root, PropertyState propertyState)
        {
            int parentLabelIndex = propertyState.GridLabelPathNames.Count - 2;

            if (parentLabelIndex < 0)
            {
                return root;
            }

            if (parentLabelIndex == 0 &&
                propertyState.GridLabelPathNames[0] == root.Label)
            {
                return root;
            }

            return FindGridItemByLabel(root, propertyState.GridLabelPathNames[parentLabelIndex]);
        }

        private GridItem FindGridItemByLabel(GridItem parent, string label)
        {
            foreach (GridItem child in parent.GridItems)
            {
                if (child.Label == label)
                {
                    return child;
                }

                GridItem result = FindGridItemByLabel(child, label);

                if (result != null)
                {
                    return result;
                }
            }

            return null;
        }

        private async Task OnPropertyGridInvalidatedAsync(PropertyState propertyState)
        {
            await SetPropertyGridItemAsync(propertyState);
        }

        private void SetRowPropertieNameWidth(Control propertyGridView)
        {
            Type gridViewType = propertyGridView.GetType();
            MethodInfo moveSplitter = gridViewType.GetMethod("MoveSplitterTo", BindingFlags.NonPublic | BindingFlags.Instance);

            if (moveSplitter != null)
            {
                moveSplitter.Invoke(propertyGridView, new object[] { ConfigurationService.Instance.DefaultConfig.PropertiesGridDefaultPropertyNameWidth });
            }
            else
            {
                PropertyInfo labelWidthProp = gridViewType.GetProperty("InternalLabelWidth", BindingFlags.NonPublic | BindingFlags.Instance);
                if (labelWidthProp != null && labelWidthProp.CanWrite)
                {
                    labelWidthProp.SetValue(propertyGridView, ConfigurationService.Instance.DefaultConfig.PropertiesGridDefaultPropertyNameWidth);
                    propertyGridView.Invalidate();
                }
            }
        }
    }
}
