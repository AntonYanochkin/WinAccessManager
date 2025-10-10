using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Collections.Generic;
using System.Linq;
using System.Security.AccessControl;
using WinAccessManager.Core.Models;
using WinAccessManager.Core.Services;

namespace WinAccessManager.UI.ViewModels
{
    abstract partial class AccessRuleViewModel : ObservableObject
    {
        // --------------------
        // Приватные поля
        // --------------------

        // --------------------
        // Observable свойства
        // --------------------
        // Поля для байндинга
        [ObservableProperty]
        private bool _inherited; 
        [ObservableProperty]
        private string _inheritedFrom; 
        //Для байндинга 
        [ObservableProperty]
        private string? _ownerName;
        [ObservableProperty]
        private string? _ownerSid;
        /// <summary>
        /// Хранит реальный тип ACE 
        /// </summary>
        [ObservableProperty]
        private AccessControlType _aCEType; // или Deny по умолчанию
        [ObservableProperty]
        private UserAccount? _user;
        // --------------------
        // Публичные свойства
        // --------------------
        public FileItemType FileType { get; set; }
        //public UserAccount? User { get; set; }
        //public string IdentityReference;
        public string FullPath { get; set; }
        public FileSystemAccessRule OriginalRule { get; set; }
        public PropagationFlags PropagationFlags { get; set; }
        // Для отображения информации
        public string ShortPermissions => OriginalRule.FileSystemRights.ToString();  //Для отображения в таблице ACE в FileRightsWindow

        public IEnumerable<AccessControlType> AccessControlTypes =>
            Enum.GetValues(typeof(AccessControlType)).Cast<AccessControlType>();//Для CreateNewAceView 
        public string DemyOrAllowType => ACEType == AccessControlType.Allow ? "Allow" : "Deny"; //Для отображения в таблице ACE в FileRightsWindow
        //public bool IsDeny => OriginalRule.AccessControlType == AccessControlType.Deny;



        //Своства для чекбоксов в UI (EditACE и ViewACE - отслеживания наследования)
        public bool IsInheritedByChildDirectories { get; set; }
        public bool IsInheritedByChildFiles { get; set; }
        public bool InheritOnly { get; set; } // Specifies that the ACE is not propagated to child objects.
        public bool NoPropagate { get; set; } // Specifies that the ACE is propagated only to child objects. This includes both container and leaf child objects.



        // Флаги для разрешений
        // Стандартные права
        public bool FullControl { get; set; }
        public bool Modify { get; set; }
        public bool ReadAndExecute { get; set; }
        public bool Read { get; set; }
        public bool Write { get; set; }
        public bool IsInherited { get; set; }
        //Расширенные права
        public bool Traverse { get; set; }
        public bool ReadAttributes { get; set; }
        public bool ReadExtendedAttributes { get; set; }
        public bool WriteAttributes { get; set; }
        public bool WriteExtendedAttributes { get; set; }
        //public bool CreateFiles { get; set; }
        //public bool CreateFolders { get; set; }
        //public bool DeleteSubfoldersAndFiles { get; set; }
        public bool Delete { get; set; }
        public bool ReadPermissions { get; set; }
        public bool ChangePermissions { get; set; }
        public bool TakeOwnership { get; set; }
        public bool Synchronize { get; set; }
       
        //############################################################################

        // Делегат для передачи результата наружу
        private Action? _onAceChanged;
        public event Action? OnAceChanged
        {
            add { _onAceChanged += value; }
            remove { _onAceChanged -= value; }
        }
        /// <summary>
        /// Генерирует событие <see cref="OnAceChanged"/>, уведомляющее подписчиков 
        /// об изменении правил доступа (ACE).
        /// </summary>
        public void RaiseAceChanged()
        {
            _onAceChanged?.Invoke();
        }
        /// <summary>
        /// Устанавливает свойства ViewModel, соответствующие базовым и расширенным правам доступа,
        /// на основе переданной маски <see cref="FileSystemRights"/>.
        /// Каждое булевое свойство (например, <see cref="FullControl"/>, <see cref="Read"/>, <see cref="Write"/>)
        /// будет установлено в <c>true</c>, если соответствующее право присутствует в <paramref name="effectiveRights"/>,
        /// и в <c>false</c> в противном случае.
        /// </summary>
        /// <param name="effectiveRights">Маска прав доступа для файла или папки, которую нужно разложить на отдельные свойства.</param>
        protected void SetBaseRights(FileSystemRights effectiveRights)
        {
            // Базовые стандартные права
            this.FullControl = effectiveRights.HasFlag(FileSystemRights.FullControl);
            this.Modify = effectiveRights.HasFlag(FileSystemRights.Modify);
            this.ReadAndExecute = effectiveRights.HasFlag(FileSystemRights.ReadAndExecute);
            this.Read = effectiveRights.HasFlag(FileSystemRights.Read);
            this.Write = effectiveRights.HasFlag(FileSystemRights.Write);

            // Расширенные права
            this.Traverse = effectiveRights.HasFlag(FileSystemRights.Traverse);
            this.ReadAttributes = effectiveRights.HasFlag(FileSystemRights.ReadAttributes);
            this.ReadExtendedAttributes = effectiveRights.HasFlag(FileSystemRights.ReadExtendedAttributes);
            this.WriteAttributes = effectiveRights.HasFlag(FileSystemRights.WriteAttributes);
            this.WriteExtendedAttributes = effectiveRights.HasFlag(FileSystemRights.WriteExtendedAttributes);
            this.Delete = effectiveRights.HasFlag(FileSystemRights.Delete);
            this.ReadPermissions = effectiveRights.HasFlag(FileSystemRights.ReadPermissions);
            this.ChangePermissions = effectiveRights.HasFlag(FileSystemRights.ChangePermissions);
            this.TakeOwnership = effectiveRights.HasFlag(FileSystemRights.TakeOwnership);
            this.Synchronize = effectiveRights.HasFlag(FileSystemRights.Synchronize);
        }



        public virtual FileSystemAccessRule CreateFileSystemAccessRule(AccessControlType accessControlType)
        {
            // Реализация по умолчанию
            throw new NotImplementedException("Нужно переопределить в наследнике");
        }
        public virtual FileSystemAccessRule EditFileSystemAccessRule()
        {
            // Реализация по умолчанию
            throw new NotImplementedException("Нужно переопределить в наследнике");
        }

        /// <summary>
        /// Команда для сохранения изменений в ACE. 
        /// </summary>
        [RelayCommand]
        private void Save()
        {
            // Сохрани изменения тут
            // Можешь вызвать какое-то событие или использовать Messenger
            SaveImpl();
        }
        /// <summary>
        /// Метод для сохранения ACE. Объявлен в классе <see cref="AccessRuleViewModel"/> и переопределен в классах потомках. Используется в <see cref="Save"/>
        /// </summary>
        protected virtual void SaveImpl()
        {
        }
        /// <summary>
        /// Добавляет или убирает указанный флаг права доступа из набора прав.
        /// </summary>
        /// <param name="rights">Текущая маска прав доступа.</param>
        /// <param name="flag">Конкретное право (флаг <see cref="FileSystemRights"/>), которое нужно включить или выключить.</param>
        /// <param name="isEnabled">
        /// Если <c>true</c>, флаг добавляется в маску (<paramref name="rights"/> | <paramref name="flag"/>). 
        /// Если <c>false</c>, флаг удаляется из маски (<paramref name="rights"/> &amp; ~<paramref name="flag"/>).
        /// </param>
        /// <returns>Обновлённая маска прав доступа с учётом изменения флага.</returns>
        public FileSystemRights UpdateRight(FileSystemRights rights, FileSystemRights flag, bool isEnabled)
        {
            if (isEnabled)
                return rights | flag; // Добавляем флаг
            else
                return rights & ~flag; // Удаляем флаг
        }
        //public virtual FileSystemAccessRule CreateFileSystemAccessRule(AccessControlType accessControlType)
        //{
        //    // Реализация по умолчанию
        //    throw new NotImplementedException("Нужно переопределить в наследнике");
        //}
        //public virtual FileSystemAccessRule EditFileSystemAccessRule()
        //{
        //    // Реализация по умолчанию
        //    throw new NotImplementedException("Нужно переопределить в наследнике");
        //}
        //[RelayCommand]
        //private void DeleteACE()
        //{
        //    PermissionService.Delete(this.FullPath, this.OriginalRule);
        //    RaiseAceChanged();
        //}
        //[RelayCommand]
        //private void OverrideAllowWithDeny()
        //{
        //    var security = PermissionService.GetSecurity(this.FullPath);
        //    PermissionService.OverrideAllowRuleWithDeny(this.FullPath, this.OriginalRule, security);
        //    RaiseAceChanged();
        //}

    }
}
