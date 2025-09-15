using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace WinAccessManager.UI.Services
{
    internal class PathMessenger
    {
        internal delegate void PathChangedEventHandler(string newPath);
        internal static event PathChangedEventHandler? PathChanged;
        public static void SendPathChanged(string newPath)
        {
            PathChanged?.Invoke(newPath);
        }
    }
}
