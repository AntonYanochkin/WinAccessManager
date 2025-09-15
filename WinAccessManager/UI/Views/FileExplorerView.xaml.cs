using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Principal;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace WinAccessManager.UI.Views
{
    /// <summary>
    /// Логика взаимодействия для FileExplorerView.xaml
    /// </summary>
    public partial class FileExplorerView : Window
    {
        public FileExplorerView()
        {
            InitializeComponent();
        }
        private void ScrollViewer_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            ScrollViewer? scv = sender as ScrollViewer;
            if (scv != null)
            {
                scv.ScrollToVerticalOffset(scv.VerticalOffset - e.Delta);
                e.Handled = true;
            }
        }
        private void TreeViewItem_PreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e)
        {
            // Просто предотвращаем выделение элемента при правом клике
            e.Handled = true;
            //            Устанавливая e.Handled = true; обработчик PreviewMouseRightButtonDownсобытий a TreeViewItem, вы перехватываете событие щелчка правой кнопкой мыши во время фазы туннелирования и отмечаете его как обработанное.Это имеет следующие последствия:

            //Сам TreeViewItemпо себе не получит последующее MouseRightButtonDown(всплывающее) событие.Это основная причина использования e.Handled = true; в этом сценарии.Поведение по умолчанию для TreeViewItemобычного MouseRightButtonDownсобытия может включать выбор элемента. Обрабатывая событие предварительного просмотра, вы предотвращаете это поведение выбора по умолчанию при щелчке правой кнопкой мыши.
            //Любые другие обработчики, расположенные дальше по маршруту туннелирования(внутри дочерних элементов TreeViewItem), не получат PreviewMouseRightButtonDownсобытие.
            //Никакие обработчики в восходящем маршруте(предки прослушивания TreeViewItem) MouseRightButtonDownне получат это событие.
        }
        public static bool IsRunningAsAdministrator()
        {
            var identity = WindowsIdentity.GetCurrent();
            var principal = new WindowsPrincipal(identity);
            return principal.IsInRole(WindowsBuiltInRole.Administrator);
        }
    }
}
