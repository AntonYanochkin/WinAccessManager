using System.Reflection.Metadata;
using System.Windows;
using WinAccessManager.UI.ViewModels;

namespace WinAccessManager.UI.Views.ManageAclViews
{
    /// <summary>
    /// Логика взаимодействия для CreateNewACE.xaml
    /// </summary>
    public partial class CreateNewACEWindow : Window
    {
        public CreateNewACEWindow(object parameter)
        {
            InitializeComponent();

            if (parameter is FilePermissionsViewModel arvm)
            {
                var vm = new CreateNewACEViewModel(arvm, () => arvm.LoadACL(), this);
                this.DataContext = vm;

                // Показать окно с использованием Show()
                this.Show();
            }
            else
            {
                throw new ArgumentException("Expected AccessRightsViewModel2 as parameter", nameof(parameter));
            }
        }

    }
}
