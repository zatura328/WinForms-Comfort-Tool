using System;
using System.Windows.Forms;

namespace WinForms_Comfort_Tool_Project.Models
{
    public class PropertyGridHook : NativeWindow
    {
        private readonly Action _save;

        public PropertyGridHook(IntPtr handle, Action save)
        {
            _save = save;
            AssignHandle(handle);
        }

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);

            switch (m.Msg)
            {
                case 0x0202: // WM_BUTTONUP
                    _save();
                    break;
            }
        }
    }
}