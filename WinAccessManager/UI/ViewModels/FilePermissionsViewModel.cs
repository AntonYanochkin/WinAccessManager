using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Collections.ObjectModel;
using System.IO;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Windows;
using WinAccessManager.Core.Models;
using WinAccessManager.Core.Services;
using WinAccessManager.UI.Views.ManageAclViews;
//НЕ ПОНЯЛ зачем SelectedInheritanceAction
namespace WinAccessManager.UI.ViewModels
{
    internal partial class FilePermissionsViewModel : ObservableObject
    {
        public bool IsFile;
        /// <summary>
        /// Да, избыточность - но это для того чтобы во View был код читаемее и  понятнее 
        /// </summary>
        public bool IsFolder => !IsFile;
        /// <summary>
        /// Полный путь к файлу
        /// </summary>
        public string FullPath { get; set; }
        /// <summary>
        /// Для UI
        /// </summary>
        public string FileName => Path.GetFileName(FullPath);
        public FileItemType FileType { get; }

        [ObservableProperty]
        public string _ownerName;
        [ObservableProperty]
        public string _ownerSid;

        [ObservableProperty]
        UserAccount? _selectedAccount;
        partial void OnSelectedAccountChanged(UserAccount? value)
        {
            if (value == null) return;
            CalculateEffectiveRights();
            //CheckUserAccess(SelectedAccount?.Name);
        }
 

        /// <summary>
        /// ui use it
        /// </summary>
        [ObservableProperty]
        AccessRuleViewModel _efectiveRight;
        /// <summary>
        /// Список всех ACE файла
        /// </summary>
        [ObservableProperty]
        ObservableCollection<AccessRuleViewModel> _aCL = new();
        /// <summary>
        /// Список пользователей и групп(Security Principals)
        /// </summary>
        [ObservableProperty]
        List<UserAccount> _userAccounts = new List<UserAccount>(); // Список пользователей и групп
        /// <summary>
        /// Для того чтобы выбирать действие с наследованием в EditInheritanceView
        /// </summary>
        [ObservableProperty]
        private InheritanceAction _selectedInheritanceAction;

        /// <summary>
        /// Создает новый экземпляр <see cref="FilePermissionsViewModel"/> 
        /// для указанного файла или директории. Загружает владельца и список ACL.
        /// </summary>
        /// <param name="fullPath">Полный путь к файлу или каталогу.</param>
        /// <param name="fType">Тип элемента файловой системы (файл или папка).</param>
        public FilePermissionsViewModel(string fullPath, FileItemType fType)
        {
            FullPath = fullPath;
            FileType = fType;
            (OwnerName, OwnerSid) = PermissionService.GetOwner(fullPath);
            UserAccounts = PermissionService.GetSecurityPrincipals(PermissionService.GetAccessControlList(this.FullPath));
            LoadACL();
        }




        /// <summary>
        /// Загружает список правил доступа (ACL) для текущего объекта файловой системы 
        /// (файл или каталог) и формирует коллекцию моделей доступа (<c>ACL</c>).
        /// </summary>
        /// <remarks>
        /// В процессе работы метод:
        /// 1. Очищает текущую коллекцию <c>ACL</c>.
        /// 2. Получает объект <see cref="FileSystemSecurity"/> с помощью <see cref="PermissionService.GetAccessControlList(string)"/>.
        /// 3. Извлекает коллекцию правил (<see cref="AuthorizationRuleCollection"/>), 
        ///    содержащих <see cref="FileSystemAccessRule"/> для пользователей и групп.
        /// 4. Для каждого правила:
        ///    - Определяет <see cref="SecurityIdentifier"/> и пытается преобразовать его в <see cref="NTAccount"/>.
        ///    - Создаёт объект <see cref="UserAccount"/> с информацией о пользователе или группе.
        ///    - В зависимости от типа объекта (файл или каталог):
        ///        - Инициализирует <see cref="DirectoryAccessRuleViewModel"/> или <see cref="FileAccessRuleViewModel"/>.
        ///        - Заполняет свойства модели (SID, имя, права, флаги наследования и распространения).
        ///        - Подписывает обработчики изменения ACE для обновления списка ACL и пересчёта прав.
        ///        - Добавляет модель в коллекцию <c>ACL</c>.
        /// 5. Устанавливает флаг <c>IsFile</c> в зависимости от типа объекта.
        /// 
        /// Примечание: в случае ошибок преобразования SID используется имя "Account Unknown".
        /// </remarks>
        /// <exception cref="System.IO.IOException">
        /// Может быть выброшено при недоступности файла или каталога.
        /// </exception>
        /// <seealso cref="FileSystemSecurity"/>
        /// <seealso cref="FileSystemAccessRule"/>
        /// <seealso cref="DirectoryAccessRuleViewModel"/>
        /// <seealso cref="FileAccessRuleViewModel"/>
        public void LoadACL()
        {
            ACL.Clear();
            FileSystemSecurity security = PermissionService.GetAccessControlList(this.FullPath);
            // Получаем ACL (Access Control List) для файла
            AuthorizationRuleCollection aclRules = security.GetAccessRules(true, true, typeof(System.Security.Principal.SecurityIdentifier));

            foreach (AuthorizationRule rule in aclRules)
            {
                IdentityReference identity = rule.IdentityReference;
                SecurityIdentifier sid = (SecurityIdentifier)rule.IdentityReference;
                // Преобразуем правило в FileSystemAccessRule
                FileSystemAccessRule fsRule = (FileSystemAccessRule)rule;
                FileSystemRights fSRights = fsRule.FileSystemRights;
                // Пытаемся преобразовать SID в читаемое имя
                string name;
                try
                {
                    name = sid.Translate(typeof(NTAccount)).Value;
                }
                catch (IdentityNotMappedException)
                {
                    // Пользователь/группа не найдена
                    name = "Account Unknown";
                }
                catch (Exception ex)
                {
                    // Добавь логер, а то отстой
                    name = "Account Unknown";
                }

                if (rule.IsInherited) SelectedInheritanceAction = InheritanceAction.EnableInheritance;
                UserAccount user = new UserAccount(sid: sid.Value, name: name, isGroup: PermissionService.IsGroup(sid));;
                //Добавляем в список ACL
                if (PermissionService.IsDirectory(this.FullPath))
                {
                    DirectoryAccessRuleViewModel dir = new DirectoryAccessRuleViewModel();
                    dir.FullPath = this.FullPath;
                    dir.FileType = FileItemType.Directory;
                    dir.Inherited = rule.IsInherited ? true : false;
                    dir.Inherited = rule.IsInherited ? true : false;
                    dir.InheritedFrom = InheritanceHelper.GetAceInheritanceSource(fsRule, this.FullPath);
                    //dir.IdentityReference = name;
                    dir.User = user;
                    dir.OriginalRule = fsRule;
                    dir.ACEType = dir.OriginalRule.AccessControlType;
                    dir.IsInheritedByChildDirectories = (rule.InheritanceFlags & InheritanceFlags.ContainerInherit) != 0;
                    dir.IsInheritedByChildFiles = (rule.InheritanceFlags & InheritanceFlags.ObjectInherit) != 0;
                    dir.PropagationFlags = fsRule.PropagationFlags;
                    dir.NoPropagate = fsRule.PropagationFlags.HasFlag(PropagationFlags.NoPropagateInherit);
                    dir.InheritOnly = fsRule.PropagationFlags.HasFlag(PropagationFlags.InheritOnly);
                    (dir.OwnerName, dir.OwnerSid) = PermissionService.GetOwner(this.FullPath);                    
                    dir.OnAceChanged += () => LoadACL();
                    dir.OnAceChanged += () => dir.SetDirectoryRights(fSRights);
                    dir.SetDirectoryRights(fSRights);
                    ACL.Add(dir);
                    IsFile = false;
                }
                else
                {
                    FileAccessRuleViewModel file = new FileAccessRuleViewModel();
                    file.FullPath = this.FullPath;
                    file.FileType = FileItemType.File;
                    file.Inherited = rule.IsInherited ? true : false;
                    file.InheritedFrom = InheritanceHelper.GetAceInheritanceSource(fsRule, this.FullPath);
                    file.User = user;
                    //file.IdentityReference = name;
                    file.OriginalRule = fsRule;
                    file.ACEType = file.OriginalRule.AccessControlType;
                    file.IsInheritedByChildDirectories = (rule.InheritanceFlags & InheritanceFlags.ContainerInherit) != 0;
                    file.IsInheritedByChildFiles = (rule.InheritanceFlags & InheritanceFlags.ObjectInherit) != 0;
                    file.PropagationFlags = fsRule.PropagationFlags;
                    file.NoPropagate = fsRule.PropagationFlags.HasFlag(PropagationFlags.NoPropagateInherit);
                    file.InheritOnly = fsRule.PropagationFlags.HasFlag(PropagationFlags.InheritOnly);
                    (file.OwnerName, file.OwnerSid) = PermissionService.GetOwner(this.FullPath);
                    file.OnAceChanged += () => LoadACL();
                    file.OnAceChanged += () => file.SetFileRights(fSRights);
                    file.SetFileRights(fSRights);
                    ACL.Add(file);
                    IsFile = true;
                }
            }
        }



        /// <summary>
        /// Вычисляет эффективные права доступа (Effective Rights) для выбранного аккаунта
        /// к текущему объекту файловой системы (файлу или каталогу).
        /// </summary>
        public void CalculateEffectiveRights()
        {
            //EffectiveRights.Clear();
            var sidString = SelectedAccount.Sid;
            FileSystemRights effectiveRights = EffectiveRightsHelper.GetEffectiveRights(this.FullPath, sidString);
            
            if (PermissionService.IsDirectory(this.FullPath))
            {
                DirectoryAccessRuleViewModel directoryRule = new DirectoryAccessRuleViewModel();

                directoryRule.SetDirectoryRights(effectiveRights);
                EfectiveRight = directoryRule;
            }
            else
            {
                FileAccessRuleViewModel fileRule = new FileAccessRuleViewModel();

                fileRule.SetFileRights(effectiveRights);
                EfectiveRight = fileRule;
            }
        }

        /// <summary>
        /// Открывает окно для просмотра правила доступа переданного через параметр. Задает DataContext окна параметром
        /// </summary>
        /// <param name="parameter">Объект типа <see cref="AccessRuleViewModel"/>, который содержит данные о правиле доступа(ACE).</param>
        [RelayCommand]
        public void OpenViewACEWindow(object parameter)
        {
            if (parameter is AccessRuleViewModel vm)
            {
                // Работай нормально
                var selectedRule = parameter as AccessRuleViewModel;
                if (selectedRule != null)
                {
                    //var window = new ViewACEPermission(selectedRule);
                    var window = new ViewACEWindow()
                    {
                        DataContext = selectedRule
                    };
                    window.Show();
                }

            }
            else
            {
                //Логер добавь
                // Можешь вывести ошибку для дебага
                //MessageBox.Show("Некорректный тип параметра для команды ViewPermissionCommand");
            }
        }
        /// <summary>
        /// Открывает окно для изменения правила доступа переданного через параметр. Задает DataContext окна параметром
        /// </summary>
        /// <param name="parameter">Объект типа <see cref="AccessRuleViewModel"/>, который содержит данные о правиле доступа(ACE).</param>
        [RelayCommand]
        public void OpenEditACEWindow(object parameter)
        {
            if (parameter is AccessRuleViewModel vm)
            {
                // Доработай нормально View
                var selectedRule = parameter as AccessRuleViewModel;
                if (selectedRule != null)
                {
                    var window = new EditACEWindow
                    { 
                        DataContext = selectedRule
                    };
                    window.Show();
                }

            }
            else
            {
                //логер
                // Можешь вывести ошибку для дебага
                //MessageBox.Show("Некорректный тип параметра для команды EditPermissionCommand");
            }
        }
        /// <summary>
        /// 
        /// </summary>
        /// <param name="parameter"></param>
        [RelayCommand]
        public void OpenCreateNewACEWindow(object parameter)
        {
            //MessageBox.Show($"{parameter.GetType()}");
            if (parameter is FilePermissionsViewModel vm)
            {
                // Работай нормально
                var selectedRule = parameter as FilePermissionsViewModel;
                if (selectedRule != null)
                {
                    var window = new CreateNewACEWindow(selectedRule);
                    // Передаем ссылку на окно в ViewModel
                    if (window.DataContext is CreateNewACEViewModel viewModel)
                    {
                        // Создаем новый экземпляр ViewModel с передачей окна
                        var newViewModel = new CreateNewACEViewModel(selectedRule, () => LoadACL(), window);
                        window.DataContext = newViewModel;
                    }
                    window.Show();
                }
            }
            else
            {
            }
        }
        /// <summary>
        /// Удаляет правило доступа (ACE) Переданную через параметр.
        /// </summary>
        /// <param name="parameter">Объект типа <see cref="AccessRuleViewModel"/>, который содержит данные о правиле доступа.</param>
        [RelayCommand]
        private void DeleteACE(object parameter)
        {
            try
            {
                if (parameter is AccessRuleViewModel selectedRule)
                {
                    if (selectedRule.OriginalRule == null || string.IsNullOrEmpty(selectedRule.FullPath))
                    {
                        //ЛОгировать надо. ViewModel не для вывода окошек
                        //
                        //MessageBox.Show("Неполные данные для удаления правила.");
                        return;
                    }

                    PermissionService.DeleteAccessRule(selectedRule.FullPath, selectedRule.OriginalRule);
                    selectedRule.RaiseAceChanged();
                    UserAccounts = PermissionService.GetSecurityPrincipals(PermissionService.GetAccessControlList(this.FullPath));
                }
                else
                {
                    //ЛОгировать надо. ViewModel не для вывода окошек

                    // Можешь вывести ошибку для дебага
                    //MessageBox.Show("Некорректный тип параметра для команды ViewPermissionCommand");
                }
            }
            catch (Exception ex)
            {
                //ЛОгировать надо. ViewModel не для вывода окошек
                //MessageBox.Show($"Exception: {ex.Message}");
            }
        }
        /// <summary>
        /// Открывает окно редактирования наследования прав у файла. 
        /// Задает этому окну как контекст данных текущую <see cref="FilePermissionsViewModel"/>
        /// </summary>
        /// <param name="parameter"></param>
        [RelayCommand]
        private void OpenEditInheritanceWindow(object parameter)
        {
            try
            {
                if (parameter is FilePermissionsViewModel vm)
                {
                    var window = new EditInhertanceWindow();
                    window.DataContext = vm;
                    window.ShowDialog();
                }
                else
                {
                    // Можешь вывести ошибку для дебага
                    //MessageBox.Show("Некорректный тип параметра для команды OpenEditInheritanceWindowCommand");
                }
            }
            catch (Exception ex)
            {
                //добавь логер
                //MessageBox.Show($"Exception: {ex.Message}");
            }
        }
        /// <summary>
        /// Изменяет наследование прав у файла и обновляет список security principals и их прав + список ACE для файла
        /// </summary>
        /// <param name="parameter">Не используется, но это пока.</param>
        [RelayCommand]
        private void EditInheritance(object parameter)
        {

            try
            {
                var action = SelectedInheritanceAction;
                PermissionService.EditInheritance(this.FullPath, action);
                //MessageBox.Show($"Применено: {action}");
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Exception: {ex.Message}");
            }
            LoadACL();
            UserAccounts = PermissionService.GetSecurityPrincipals(PermissionService.GetAccessControlList(this.FullPath));
        }
    }
}
