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
    partial class FileAccessRuleViewModel : AccessRuleViewModel
    {
        /// <summary>
        /// Устанавливает свойства ViewModel, соответствующие базовым и расширенным правам доступа для файлов,
        /// на основе переданной маски <see cref="FileSystemRights"/>.
        /// 
        /// Каждое булевое свойство (например, <see cref="FullControl"/>, <see cref="Read"/>, <see cref="Write"/>)
        /// будет установлено в <c>true</c>, если соответствующее право присутствует в <paramref name="effectiveRights"/>,
        /// и в <c>false</c> в противном случае.
        /// </summary>
        /// <param name="effectiveRights">Маска прав доступа для файла или папки, которую нужно разложить на отдельные свойства.</param>
        public void SetFileRights(FileSystemRights rights)
        {
            SetBaseRights(rights);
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
                PermissionService.ReplaceAccessRule(this.FullPath, this.OriginalRule, newRule); //раньше этот метод назывался Applypermissions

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

            PropagationFlags propagationFlags = PropagationFlags.None;
            AccessControlType accessControlType = OriginalRule.AccessControlType;
            return new FileSystemAccessRule(account,
                                    fileSystemRights,
                                    inheritanceFlags,
                                    propagationFlags,
                                    accessControlType);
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
            if (FullControl) rights |= FileSystemRights.FullControl;
            if (Modify) rights |= FileSystemRights.Modify;
            if (ReadAndExecute) rights |= FileSystemRights.ReadAndExecute;
            if (Read) rights |= FileSystemRights.Read;
            if (Write) rights |= FileSystemRights.Write;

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

            return rights;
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

            PropagationFlags propagationFlags = PropagationFlags.None; 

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
            // Сравниваем текущие права с оригинальными
            return currentRights != OriginalRule?.FileSystemRights;
        }
        /// <summary>
        /// Пересчитывает набор прав доступа <see cref="FileSystemRights"/> на основе исходных значений 
        /// и текущего состояния флагов в модели.
        /// </summary>
        /// <param name="originalRights">
        /// Исходные права доступа, которые будут взяты за основу.
        /// </param>
        /// <returns>
        /// Обновлённый набор прав доступа <see cref="FileSystemRights"/>, 
        /// включающий или исключающий стандартные и специфичные права 
        /// (например, <c>FullControl</c>, <c>Modify</c>, <c>Read</c>, <c>Write</c>, 
        /// <c>Traverse</c>, <c>Delete</c>, <c>ChangePermissions</c> и др.) 
        /// в зависимости от текущих значений соответствующих свойств модели.
        /// </returns>
        /// <remarks>
        /// Нигде не используется
        /// </remarks>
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
