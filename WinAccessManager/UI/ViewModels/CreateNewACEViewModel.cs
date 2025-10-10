using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.Generic;
using System.Data;
using System.DirectoryServices.AccountManagement;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using WinAccessManager.Core.Models;
using WinAccessManager.Core.Services;

namespace WinAccessManager.UI.ViewModels
{
    partial class CreateNewACEViewModel : ObservableObject
    {
        private Window _window; // Ссылка на окно
        [ObservableProperty]
        private AccessRuleViewModel? _ruleVM;

        [ObservableProperty]
        public List<UserAccount>? _principals;
        [ObservableProperty]
        UserAccount? _selectedPrincipal;
        partial void OnSelectedPrincipalChanged(UserAccount? value)
        {
            if (value == null) return;
            RuleVM!.User = value;
            RuleVM.User.Name = value.Name;
        }
        /// <summary>
        /// Инициализирует новый экземпляр <see cref="CreateNewACEViewModel"/> 
        /// для создания правила доступа (ACE) на основе переданной информации о файле или директории.
        /// </summary>
        /// <param name="accessRights">Объект <see cref="FilePermissionsViewModel"/>, содержащий информацию о типе ресурса (файл, каталог, диск),
        /// его полном пути, а также о владельце (SID и имя). Используется для инициализации <see cref="CreateNewACEViewModel"/></param>
        /// <param name="aceChangedCallback">Делегат <see cref="Action"/>, который будет вызван при изменении правила доступа (ACE).
        /// Подписывается на событие <c>OnAceChanged</c> внутри RuleVM.</param>
        /// <param name="window">Ссылка на родительское окно WPF (<see cref="Window"/>), 
        /// в котором создаётся правило доступа.</param>
        public CreateNewACEViewModel(FilePermissionsViewModel accessRights, Action aceChangedCallback, Window? window)
        {
            _window = window; // Сохраняем ссылку на окно
            switch (accessRights.FileType)
            {
                case FileItemType.File:
                    this.RuleVM = new FileAccessRuleViewModel();
                    this.RuleVM.FileType = FileItemType.File;
                    this.RuleVM.FullPath = accessRights.FullPath;
                    break;
                case FileItemType.Directory:
                    this.RuleVM = new DirectoryAccessRuleViewModel();
                    this.RuleVM.FileType = FileItemType.Directory;
                    this.RuleVM.FullPath = accessRights.FullPath;
                    break;
                // в данном случае диск это корневая папка и обрабатывать будем как папку
                case FileItemType.Drive:
                    this.RuleVM = new DirectoryAccessRuleViewModel();
                    this.RuleVM.FileType = FileItemType.Drive; //только для UI 
                    this.RuleVM.FullPath = accessRights.FullPath;
                    break;
            }
            if (RuleVM == null) return; 
            this.RuleVM.OnAceChanged += aceChangedCallback;

            this.RuleVM.OwnerSid = accessRights.OwnerSid;
            this.RuleVM.OwnerName = accessRights.OwnerName;
            this.Principals = GetAllPrincipals();
        }
        /// <summary>
        /// Возвращает только все сиды из локальных группб локальных пользователей, well-known SID.
        /// </summary>
        /// <returns>
        /// Коллекция <see cref="UserAccount"/>, включающая:
        /// <list type="bullet">
        ///   <item><description>Локальных пользователей (<see cref="UserPrincipal"/>) с их SID и именем.</description></item>
        ///   <item><description>Локальные группы (<see cref="GroupPrincipal"/>) с их SID и именем.</description></item>
        ///   <item><description>Все значения <see cref="WellKnownSidType"/>, доступные в системе, 
        /// преобразованные в <see cref="SecurityIdentifier"/> и по возможности в <see cref="NTAccount"/>.</description></item>
        /// </list>
        /// </returns>
        public List<UserAccount> GetAllPrincipals()
        {
            List<UserAccount> principals = new List<UserAccount>();
            using (PrincipalContext ctx = new PrincipalContext(ContextType.Machine))
            {
                // --- Пользователи ---
                var userSearcher = new PrincipalSearcher(new UserPrincipal(ctx));
                foreach (var result in userSearcher.FindAll())
                {
                    if (result.Sid != null)
                    {
                        principals.Add(new UserAccount(sid: result.Sid.ToString(),
                                                        name: result.Name,
                                                        isGroup: false));
                    }
                }

                // --- Группы ---
                var groupSearcher = new PrincipalSearcher(new GroupPrincipal(ctx));
                foreach (var result in groupSearcher.FindAll())
                {
                    if (result.Sid != null)
                    {
                        // Убираем дубликаты (могут быть, если группа и пользователь имеют одно имя)
                        if (!principals.Any(p => p.Sid == result.Sid.ToString()))
                        {
                            principals.Add(new UserAccount(sid: result.Sid.ToString(),
                                                        name: result.Name,
                                                        isGroup: true));
                        }
                    }
                }
                // --- WellKnownSidTypes ---
                foreach (WellKnownSidType sidType in Enum.GetValues(typeof(WellKnownSidType)))
                {
                    try
                    {
                        var sid = new SecurityIdentifier(sidType, null);
                        string name;
                        try
                        {
                            // пробуем перевести SID в NTAccount
                            name = sid.Translate(typeof(NTAccount)).ToString();
                        }
                        catch
                        {
                            // если не удалось (например, неизвестный SID) — оставляем "Unknown"
                            name = $"{sidType}" != null ? $"{sidType}" : "Unknown";
                        }
                        principals.Add(new UserAccount(sid: sid.Value,
                                                        name: name,
                                                        isGroup: PermissionService.IsGroup(sid)));
                        Console.WriteLine($"{sidType} = {sid.Value}");
                    }
                    catch { }
                }
            }
            return principals;
        }
        /// <summary>
        /// Сохраняет новое правило доступа (ACE) для выбранного объекта (файла, папки или диска).
        /// </summary>
        [RelayCommand]
        public void Save()
        {

            //Principal - CreateFileSystemAccessRule работает с IdentityReference Ex. IdentityReference account = new System.Security.Principal.NTAccount(this.IdentityReference);
            // RuleVM.IdentityReference это String которой присваивают Name. САм ы шоке какого монстра создал
            //Поэтому в OnSelectedPrincipalChanged делаю такую if (value == null) return;
            //RuleVM.User = value;
            //RuleVM.IdentityReference = value.Name;
            if (RuleVM.User.Name == null) { MessageBox.Show("Выберете субъект"); return; } // Не хорошо когда ViewModel хоть как-то отвечает за представление

            //У меня нет отедльного потомка AccessRuleViewModel для дисков поэтому буду обрабатывать диск как папку
            RuleVM.FileType = FileItemType.Directory;
            // чекбоксы permissions и Inheritance propogation
            FileSystemAccessRule newRule = RuleVM.CreateFileSystemAccessRule(RuleVM.ACEType);
            InheritanceAction inheritanceAction = InheritanceAction.KeepUnchanged;//Ведь мы не переопределяем унаследованное правило, а создаем новое
            PermissionService.AddAccessRule(RuleVM.FullPath, newRule);
            RuleVM.RaiseAceChanged();
            // Закрываем окно после успешного сохранения
            _window?.Close();
        }
    }
}
