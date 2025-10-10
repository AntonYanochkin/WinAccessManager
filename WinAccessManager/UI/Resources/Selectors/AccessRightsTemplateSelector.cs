using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using WinAccessManager.UI.ViewModels;

namespace WinAccessManager.UI.Resources.Selectors
{
    internal class AccessRightsTemplateSelector : DataTemplateSelector
    {
        public DataTemplate FileTemplate { get; set; }
        public DataTemplate FolderTemplate { get; set; }
        public override DataTemplate SelectTemplate(object item, DependencyObject container)
        {
            //MessageBox.Show(item?.GetType().Name); // или Debug.WriteLine
            return item switch
            {
                DirectoryAccessRuleViewModel => FolderTemplate,
                FileAccessRuleViewModel => FileTemplate,
                _ => base.SelectTemplate(item, container)
            };
        }
    }
}
