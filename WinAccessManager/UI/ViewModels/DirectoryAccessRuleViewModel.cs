using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using WinAccessManager.Core.Services;

namespace WinAccessManager.UI.ViewModels
{
    partial class DirectoryAccessRuleViewModel : AccessRuleViewModel
    {

        //Своства для отслеживания наследования
        public bool IsInheritedByChildDirectories { get; set; }
        public bool IsInheritedByChildFiles { get; set; }
        public bool InheritOnly { get; set; }
        public bool NoPropagate { get; set; }
        /// <summary>
        /// Описывает текстом как будет применятся наследование (для UI)
        /// </summary>
        public string InheritanceDescription
        {
            get
            {
                bool inheritanceNone = OriginalRule.InheritanceFlags == InheritanceFlags.None;
                bool inheritanceContainerInherit = OriginalRule.InheritanceFlags.HasFlag(InheritanceFlags.ContainerInherit); // Наследуется на подпапки
                bool inheritanceObjectInherit = OriginalRule.InheritanceFlags.HasFlag(InheritanceFlags.ObjectInherit);   // Наследуется на файлы

                bool propogationNone = OriginalRule.PropagationFlags == PropagationFlags.None;   // Стандартное наследование (передаётся дальше)
                bool propogationNoPropagateInherit = OriginalRule.PropagationFlags.HasFlag(PropagationFlags.NoPropagateInherit); // Наследуется на 1 уровень, но дальше не идёт
                bool propogationInheritOnly = OriginalRule.PropagationFlags.HasFlag(PropagationFlags.InheritOnly);  // Только унаследованные объекты (не применяется к текущему)


                if (inheritanceNone) return "К текущей папке";
                if (propogationNone)
                {
                    if (inheritanceContainerInherit && inheritanceObjectInherit) return "К текущей папке, файлам внутри и подпапкам";
                    if (inheritanceContainerInherit) return "К текущей папке и подпапкам";
                    if (inheritanceObjectInherit) return "К текущей папке и файлам внутри";
                }
                if (propogationNoPropagateInherit && propogationInheritOnly)
                {
                    if (inheritanceContainerInherit && inheritanceObjectInherit) return "К файлам внутри и подпапкам(не рекурсивно)";
                    if (inheritanceContainerInherit) return "К подпапкам(не рекурсивно)";
                    if (inheritanceObjectInherit) return "К файлам внутри";
                }
                if (propogationNoPropagateInherit)
                {
                    if (inheritanceContainerInherit && inheritanceObjectInherit) return "К текущей папке, файлам внутри и подпапкам(не рекурсивно)";
                    if (inheritanceContainerInherit) return "К текущей папке и подпапкам(не рекурсивно)";
                    if (inheritanceObjectInherit) return "К текущей папке и файлам внутри";
                }
                if (propogationInheritOnly)
                {
                    if (inheritanceContainerInherit && inheritanceObjectInherit) return "К файлам внутри и подпапкам";
                    if (inheritanceContainerInherit) return "К подпапкам";
                    if (inheritanceObjectInherit) return "К файлам внутри";
                }

                // fallback, если что-то нестандартное
                return "Особое применение";
            }
        }
        public PropagationFlags PropagationFlags { get; set; }


        // Специфичные права для папок
        public bool ListDirectory { get; set; }
        public bool CreateFiles { get; set; }
        public bool CreateFolders { get; set; }
        public bool DeleteSubfoldersAndFiles { get; set; }

        /// <summary>
        /// Устанавливает свойства ViewModel, соответствующие базовым и расширенным правам доступа для директорий,
        /// на основе переданной маски <see cref="FileSystemRights"/>
        /// </summary>
        /// <param name="effectiveRights">Маска прав доступа для файла или папки, которую нужно разложить на отдельные свойства.</param>
        public void SetDirectoryRights(FileSystemRights effectiveRights)
        {
            SetBaseRights(effectiveRights);

            this.ListDirectory = effectiveRights.HasFlag(FileSystemRights.ListDirectory);
            this.CreateFiles = effectiveRights.HasFlag(FileSystemRights.CreateFiles);
            this.CreateFolders = effectiveRights.HasFlag(FileSystemRights.CreateDirectories);
            this.DeleteSubfoldersAndFiles = effectiveRights.HasFlag(FileSystemRights.DeleteSubdirectoriesAndFiles);
        }
        /// <summary>
        /// Сохраняет изменения в ACE(На основе полей и свойств модели)
        /// </summary>
        protected override void SaveImpl()
        {
            //if (!AreRightsChanged())
            //{
            //    MessageBox.Show("Не изменили вы права");
            //    return;
            //}

            try
            {
                // 1. Создаём новое правило
                FileSystemAccessRule newRule = EditFileSystemAccessRule();

                // 2. Применяем изменения на диск
                PermissionService.ReplaceAccessRule(this.FullPath, this.OriginalRule, newRule);

                // 3. Обновляем локальное состояние (модель)
                OriginalRule = newRule;

                // 4. Сообщаем об успешном сохранении

                //MessageBox.Show("Сохранили права для папки (DirectoryAccessRuleViewModel)");
                RaiseAceChanged();
            }
            catch (UnauthorizedAccessException)
            {
                MessageBox.Show("Нет прав на изменение ACL. Запустите приложение от имени администратора.");
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка при сохранении прав: {ex.Message}");
            }
        }
        /// <summary>
        /// Создаёт новое правило доступа(ACE) на основе текущего состояния модели представления (Используется в <see cref="SaveImpl"/>)
        /// </summary>
        /// <returns>
        /// Новый экземпляр <see cref="FileSystemAccessRule"/>
        /// </returns>
        public override FileSystemAccessRule EditFileSystemAccessRule()
        {
            IdentityReference account = new System.Security.Principal.NTAccount(this.User.Name);
            FileSystemRights fileSystemRights = CollectRightsFromFlags();

            InheritanceFlags inheritanceFlags = InheritanceFlags.None;

            if (IsInheritedByChildDirectories)
            {
                inheritanceFlags |= InheritanceFlags.ContainerInherit;
            }

            if (IsInheritedByChildFiles)
            {
                inheritanceFlags |= InheritanceFlags.ObjectInherit;
            }
            PropagationFlags propagationFlags = PropagationFlags.None;

            if (InheritOnly)
            {
                propagationFlags |= PropagationFlags.InheritOnly;
            }

            if (NoPropagate)
            {
                propagationFlags |= PropagationFlags.NoPropagateInherit;
            }

            AccessControlType accessControlType = OriginalRule.AccessControlType;
            return new FileSystemAccessRule(account,
                                    fileSystemRights,
                                    inheritanceFlags,
                                    propagationFlags,
                                    accessControlType);
        }

        /// <summary>
        /// Создаёт новое правило доступа(ACE) на основе текущего состояния модели представления (Используется в <see cref="CreateNewACEViewModel"/> для генереации ACE)
        /// </summary>
        /// <param name="accessControlType">Тип доступа, который будет применён к правилу:
        /// <see cref="AccessControlType.Allow"/> — разрешить доступ, 
        /// <see cref="AccessControlType.Deny"/> — запретить доступ.
        /// </param>
        /// <returns>Экземпляр <see cref="FileSystemAccessRule"/></returns>
        public override FileSystemAccessRule CreateFileSystemAccessRule(AccessControlType accessControlType)
        {
            IdentityReference account = new System.Security.Principal.NTAccount(this.User.Name);
            FileSystemRights fileSystemRights = CollectRightsFromFlags();

            InheritanceFlags inheritanceFlags = InheritanceFlags.None;

            if (IsInheritedByChildDirectories)
            {
                inheritanceFlags |= InheritanceFlags.ContainerInherit;
            }

            if (IsInheritedByChildFiles)
            {
                inheritanceFlags |= InheritanceFlags.ObjectInherit;
            }
            PropagationFlags propagationFlags = PropagationFlags.None;

            if (InheritOnly)
            {
                propagationFlags |= PropagationFlags.InheritOnly;
            }

            if (NoPropagate)
            {
                propagationFlags |= PropagationFlags.NoPropagateInherit;
            }

            return new FileSystemAccessRule(account,
                                    fileSystemRights,
                                    inheritanceFlags,
                                    propagationFlags,
                                    accessControlType);
        }
        /// <summary>
        /// Проверяет, изменились ли права доступа или параметры наследования по сравнению с исходным правилом <see cref="OriginalRule"/>.
        /// </summary>
        /// <returns>
        /// <c>true</c>, если текущее состояние прав или флагов наследования отличается от сохранённых в <see cref="OriginalRule"/>; 
        /// в противном случае — <c>false</c>.
        /// </returns>
        public bool AreRightsChanged()
        {
            FileSystemRights currentRights = CollectRightsFromFlags();
            bool rightsChanged = currentRights != OriginalRule?.FileSystemRights;

            // Получаем текущие флаги наследования и рапросрстранения из OriginalRule
            bool originalContainerInherit = OriginalRule.InheritanceFlags.HasFlag(InheritanceFlags.ContainerInherit);
            bool originalObjectInherit = OriginalRule.InheritanceFlags.HasFlag(InheritanceFlags.ObjectInherit);
            bool originalInheritOnly = OriginalRule.PropagationFlags.HasFlag(PropagationFlags.InheritOnly);
            bool originalNoPropagate = OriginalRule.PropagationFlags.HasFlag(PropagationFlags.NoPropagateInherit);

            bool inheritanceChanged =
                originalContainerInherit != IsInheritedByChildDirectories ||
                originalObjectInherit != IsInheritedByChildFiles ||
                originalInheritOnly != InheritOnly ||
                originalNoPropagate != NoPropagate;

            return rightsChanged || inheritanceChanged;
        }
        /// <summary>
        /// Формирует маску прав <see cref="FileSystemRights"/> на основе текущих булевых свойств ViewModel.
        /// Каждое установленное свойство (например, <see cref="FullControl"/>, <see cref="Read"/>, <see cref="Write"/>) 
        /// добавляет соответствующий флаг в итоговую маску.
        /// </summary>
        /// <returns>
        /// Маска прав <see cref="FileSystemRights"/>, отражающая выбранные в ViewModel разрешения.
        /// </returns>
        private FileSystemRights CollectRightsFromFlags()
        {
            FileSystemRights rights = new FileSystemRights();
            // Стандартные права
            if (FullControl) rights |= FileSystemRights.FullControl;
            if (Modify) rights |= FileSystemRights.Modify;
            if (ReadAndExecute) rights |= FileSystemRights.ReadAndExecute;
            if (Read) rights |= FileSystemRights.Read;
            if (Write) rights |= FileSystemRights.Write;

            // Расширенные права
            if (Traverse) rights |= FileSystemRights.Traverse;
            if (ReadAttributes) rights |= FileSystemRights.ReadAttributes;
            if (ReadExtendedAttributes) rights |= FileSystemRights.ReadExtendedAttributes;
            if (WriteAttributes) rights |= FileSystemRights.WriteAttributes;
            if (WriteExtendedAttributes) rights |= FileSystemRights.WriteExtendedAttributes;
            if (Delete) rights |= FileSystemRights.Delete;
            if (ReadPermissions) rights |= FileSystemRights.ReadPermissions;
            if (ChangePermissions) rights |= FileSystemRights.ChangePermissions;
            if (TakeOwnership) rights |= FileSystemRights.TakeOwnership;
            if (Synchronize) rights |= FileSystemRights.Synchronize;

            // Специфичные для папок
            if (ListDirectory) rights |= FileSystemRights.ListDirectory;
            if (CreateFiles) rights |= FileSystemRights.CreateFiles;
            if (CreateFolders) rights |= FileSystemRights.CreateDirectories;
            if (DeleteSubfoldersAndFiles) rights |= FileSystemRights.DeleteSubdirectoriesAndFiles;

            return rights;
        }
        /// <summary>
        /// Нигде не используется
        /// </summary>
        /// <param name="originalRights"></param>
        /// <returns></returns>
        private FileSystemRights CalculateCurrentRights(FileSystemRights originalRights)
        {
            FileSystemRights updatedRights = originalRights;

            // Стандартные права
            updatedRights = UpdateRight(updatedRights, FileSystemRights.FullControl, FullControl);
            updatedRights = UpdateRight(updatedRights, FileSystemRights.Modify, Modify);
            updatedRights = UpdateRight(updatedRights, FileSystemRights.ReadAndExecute, ReadAndExecute);
            updatedRights = UpdateRight(updatedRights, FileSystemRights.Read, Read);
            updatedRights = UpdateRight(updatedRights, FileSystemRights.Write, Write);

            // Специфичные права
            updatedRights = UpdateRight(updatedRights, FileSystemRights.Traverse, Traverse);
            updatedRights = UpdateRight(updatedRights, FileSystemRights.ReadAttributes, ReadAttributes);
            updatedRights = UpdateRight(updatedRights, FileSystemRights.ReadExtendedAttributes, ReadExtendedAttributes);
            updatedRights = UpdateRight(updatedRights, FileSystemRights.WriteAttributes, WriteAttributes);
            updatedRights = UpdateRight(updatedRights, FileSystemRights.WriteExtendedAttributes, WriteExtendedAttributes);
            updatedRights = UpdateRight(updatedRights, FileSystemRights.Delete, Delete);
            updatedRights = UpdateRight(updatedRights, FileSystemRights.ReadPermissions, ReadPermissions);
            updatedRights = UpdateRight(updatedRights, FileSystemRights.ChangePermissions, ChangePermissions);
            updatedRights = UpdateRight(updatedRights, FileSystemRights.TakeOwnership, TakeOwnership);
            updatedRights = UpdateRight(updatedRights, FileSystemRights.Synchronize, Synchronize);

            // Специфичные для папок
            updatedRights = UpdateRight(updatedRights, FileSystemRights.ListDirectory, ListDirectory);
            updatedRights = UpdateRight(updatedRights, FileSystemRights.CreateFiles, CreateFiles);
            updatedRights = UpdateRight(updatedRights, FileSystemRights.CreateDirectories, CreateFolders);
            updatedRights = UpdateRight(updatedRights, FileSystemRights.DeleteSubdirectoriesAndFiles, DeleteSubfoldersAndFiles);

            return updatedRights;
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
        //private FileSystemRights UpdateRight(FileSystemRights rights, FileSystemRights flag, bool isEnabled)
        //{
        //    if (isEnabled)
        //        return rights | flag; // Добавляем флаг
        //    else
        //        return rights & ~flag; // Удаляем флаг
        //}

    }
}
