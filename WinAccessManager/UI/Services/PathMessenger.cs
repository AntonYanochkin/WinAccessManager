using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace WinAccessManager.UI.Services
{
    /// <summary>
    /// Предоставляет механизм для отправки уведомлений об изменении пути между FIleExplorerViewModel и FileItemViewModel
    /// </summary>
    internal class PathMessenger
    {
        internal delegate void PathChangedEventHandler(string newPath);
        internal static event PathChangedEventHandler? PathChanged;
        /// <summary>
        /// Отправляет уведомление о том, что путь был изменён
        /// </summary>
        /// <param name="newPath">Новый путь, который нужно передать подписчикам события</param>
        public static void SendPathChanged(string newPath)
        {
            PathChanged?.Invoke(newPath);
        }
    }
}
