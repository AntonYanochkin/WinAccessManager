using System;
using System.Collections.Generic;
using System.DirectoryServices.AccountManagement;
using System.IO;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Xml.Linq;
using WinAccessManager.Core.Models;

namespace WinAccessManager.Core.Services
{
    internal class PermissionService
    {
        /// <summary>
        /// Заменяет существующее правило доступа(ACE) на новое для указанного файла или директории.
        /// </summary>
        /// <param name="path">Полный путь к файлу или директории по указанному пути.</param>
        /// <param name="originalRule">Текушие ACL файла или директории.</param>
        /// <param name="newRule">Новое ACE для файла, путь к которому <see cref="path"/>.</param>
        static public void ReplaceAccessRule(string path, FileSystemAccessRule originalRule, FileSystemAccessRule newRule/*, InheritanceAction inheritanceAction*/)
        {
            try
            {
                var security = GetAccessControlList(path);
                if (originalRule != null && !originalRule.IsInherited)
                {
                    security.RemoveAccessRuleSpecific(originalRule);
                }

                // Добавляем новое правило
                security.AddAccessRule(newRule);

                // Применяем изменения
                PermissionService.SetAccessControlList(path, security);
            }
            catch (Exception ex) { throw ex; }
            //catch (UnauthorizedAccessException ex)
            //{
            //    //Потом добавь логгер
            //    _ = ex; // чтобы компилятор не ругался
            //}
            //catch (Exception ex)
            //{
            //    _ = ex; // чтобы компилятор не ругался
            //    //Потом добавь логгер
            //}
        }
        /// <summary>
        /// Добавляет новое правило доступа (ACE) для указанного файла или директории.
        /// </summary>
        /// <param name="path">Полный путь к файлу или директории по указанному пути.</param>
        /// <param name="newRule">Новое ACE для файла, путь к которому <see cref="path"/>.</param>
        static public void AddAccessRule(string path,  FileSystemAccessRule newRule/*, InheritanceAction inheritanceAction*/)
        {
            try
            {
                var security = GetAccessControlList(path);

                // Добавляем новое правило
                security.AddAccessRule(newRule);

                // Применяем изменения
                PermissionService.SetAccessControlList(path, security);
            }
            catch (UnauthorizedAccessException ex)
            {
                //Потом добавь логгер
                _ = ex; // чтобы компилятор не ругался
            }
            catch (Exception ex)
            {
                _ = ex; // чтобы компилятор не ругался
                //Потом добавь логгер
            }
        }
        /// <summary>
        /// Получает ACL (<see cref="DirectoryInfo"/> или <see cref="FileInfo"/>) файла
        /// </summary>
        /// <param name="path">Полный путь к файлу или директории по указанному пути.</param>
        /// <returns>Возваращает <see cref="FileSystemSecurity"/></returns>
        public static FileSystemSecurity GetAccessControlList(string path)
        {
            return IsDirectory(path)
                ? new DirectoryInfo(path).GetAccessControl()
                : new FileInfo(path).GetAccessControl();
        }
        /// <summary>
        /// Применяет правила доступа (ACL) к файлу или директории по указанному пути.
        /// </summary>
        /// <param name="path">Полный путь к объекту файловой системы (файл или директория).</param>
        /// <param name="security">Объект <see cref="FileSecurity"/> или <see cref="DirectorySecurity"/>),
        /// содержащий список правил доступа, которые будут применены.</param>
        // The FileSystemSecurity class is the base class for the FileSecurity and DirectorySecurity classes.
        // The FileSystemSecurity class represents access and audit rights as a set of rules. Each access rule
        // is represented by a FileSystemAccessRule object, while each audit rule is represented by a FileSystemAuditRule object.
        public static void SetAccessControlList(string path, FileSystemSecurity security)
        {
            if (IsDirectory(path))
                new DirectoryInfo(path).SetAccessControl((DirectorySecurity)security);
            else
                new FileInfo(path).SetAccessControl((FileSecurity)security);
        }
        /// <summary>
        ///  Проверяет является ли указанный в аргументе полный путь  - директорией.
        /// </summary>
        /// <param name="path">Полный путь к объекту файловой системы (файл или директория).</param>
        /// <returns>Возвращает true если есть директория у которой полный путь как у аргумента и false в противном случае.</returns>
        public static bool IsDirectory(string path)
        {
            return File.GetAttributes(path).HasFlag(FileAttributes.Directory);
        }
        /// <summary>
        /// Определяет владельца указанного объекта файловой системы (файла или директории).
        /// </summary>
        /// <param name="filePath">Полный путь к объекту файловой системы (файл или директория).</param>
        /// <returns>Кортеж из двух строк:
        /// <list type="bullet">
        /// <item>
        /// <description><c>name</c> — имя владельца (учётная запись Windows).</description>
        /// </item>
        /// <item>
        /// <description><c>sid</c> — SID владельца (идентификатор безопасности).</description>
        /// </item>
        /// </list>
        /// В случае ошибки возвращает ("&lt;ошибка&gt;", "&lt;ошибка&gt;").</returns>
        public static (string name, string sid) GetOwner(string filePath)
        {
            IdentityReference? ownerSid;
            IdentityReference? ownerName;
            try
            {
                FileSystemSecurity fileSecurity = GetAccessControlList(filePath);
                ownerSid = fileSecurity.GetOwner(typeof(SecurityIdentifier));
                ownerName = fileSecurity.GetOwner(typeof(NTAccount));
                if (ownerName == null || ownerSid == null) return ("<ошибка>", "<ошибка>");
                return (ownerName.Value, ownerSid.Value);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Ошибка: {ex.Message}");
                return ("<ошибка>", "<ошибка>");
            }
        }
        /// <summary>
        /// Определяет, является ли указанный SID (Security Identifier) группой безопасности 
        /// в контексте локальной машины.
        /// </summary>
        /// <param name="sid">
        /// Идентификатор безопасности (<see cref="SecurityIdentifier"/>), 
        /// для которого выполняется проверка.
        /// </param>
        /// <returns>
        /// <c>true</c>, если SID соответствует группе безопасности; 
        /// в противном случае — <c>false</c>.  
        /// В случае ошибки метод также возвращает <c>false</c>.</returns>
        public static bool IsGroup(SecurityIdentifier sid)
        {
            try
            {
                using (var context = new System.DirectoryServices.AccountManagement.PrincipalContext(ContextType.Machine))
                {
                    var principal = System.DirectoryServices.AccountManagement.Principal.FindByIdentity(context, sid.Value);
                    return principal is System.DirectoryServices.AccountManagement.GroupPrincipal;
                }
            }
            catch
            {
                //Потом добавь логгер
                return false;
            }
        }
        /// <summary>
        /// Возвращает список security principals из ACL указанного объекта файловой системы
        /// </summary>
        /// <param name="security">Объект <see cref="FileSystemSecurity"/>, содержащий правила доступа (ACL).</param>
        /// <returns>Коллекция <see cref="UserAccount"/>, включающая пользователей и группы 
        /// (SID, имя и признак "является ли группой"), для которых заданы права.</returns>
        public static List<UserAccount> GetSecurityPrincipals(FileSystemSecurity security)
        {
            //Список который возвращаем из метода
            List<UserAccount> userAccounts = new List<UserAccount>();
            //Вспомогательный список чтобы не было дубликатов 
            HashSet<SecurityIdentifier> seenAccounts = new HashSet<SecurityIdentifier>();
            // Получаем коллекцию правил доступа (AuthorizationRuleCollection) из ACL объекта:
            AuthorizationRuleCollection aclRules = security.GetAccessRules(true, true, typeof(SecurityIdentifier));

            foreach (AuthorizationRule rule in aclRules)
            {
                if (rule is FileSystemAccessRule fsRule) //Берем каждый ACE(fsRule)
                { // Получаем из него SID
                    var sid = (SecurityIdentifier)fsRule.IdentityReference;
                    //Если в списке аккаунтов такой SID уже есть идем дальше
                    if (seenAccounts.Contains(sid))
                        continue;
                    //Иначе добавляем его в список аккаунтов
                    seenAccounts.Add(sid);

                    string name;
                    try
                    {
                        name = sid.Translate(typeof(NTAccount)).Value;
                    }
                    catch(IdentityNotMappedException ) 
                    {
                        name = "Account Unknown";
                    }
                    bool isGroup = IsGroup(sid);

                    userAccounts.Add(new UserAccount(name: name, sid: sid.Value, isGroup: isGroup) );
                    //{
                    //    Name = name,
                    //    Sid = sid.Value,
                    //    IsGroup = isGroup
                    //});                    
                        //Добавь логгер                   
                }
            }
            return userAccounts;
        }
        /// <summary>
        /// Возвращает имя директории от которой унаследовано ACE от 
        /// </summary>
        /// <param name="targetRule"></param>
        /// <param name="path"></param>
        /// <returns></returns>
        /// <exception cref="FileNotFoundException"></exception>
        public static string? InheritedFrom(FileSystemAccessRule targetRule, string path)
        {
            DirectoryInfo? current; 

            if (File.Exists(path))
            {
                current = new FileInfo(path)?.Directory; //получим род директорию
            }
            else if (Directory.Exists(path))
            {
                current = new DirectoryInfo(path);
            }
            else
            {
                throw new FileNotFoundException("Указанный путь не существует.", path);
            }

            // Поднимаемся по дереву, начиная с path (если это папка) или родителя файла
            while (current != null)
            {
                try
                {
                    var acl = current.GetAccessControl();
                    var rules = acl.GetAccessRules(true, false, typeof(NTAccount));

                    foreach (FileSystemAccessRule rule in rules)
                    {
                        if (!rule.IsInherited &&
                            rule.IdentityReference.Value == targetRule.IdentityReference.Value &&
                            rule.AccessControlType == targetRule.AccessControlType &&
                            (rule.FileSystemRights) == (targetRule.FileSystemRights) &&
                            rule.InheritanceFlags == targetRule.InheritanceFlags &&
                            rule.PropagationFlags == targetRule.PropagationFlags)
                        {
                            return current.FullName;
                        }
                    }

                    current = current.Parent;
                }
                catch (UnauthorizedAccessException)
                {
                    //добавь логи
                    current = current?.Parent; //продолжим выполнение цикла дальше с родительской директории
                }
            }

            return null;
        }
        /// <summary>
        /// Какая-то ерунда использовавшиеся в <see cref="InheritedFrom"/>
        /// </summary>
        /// <param name="rights"></param>
        /// <returns></returns>
        private static FileSystemRights NormalizeRights(FileSystemRights rights)
        {
            // Убираем лишние флаги вроде Synchronize, которые могут "приклеиваться"
            return rights & ~FileSystemRights.Synchronize;
        }
        /// <summary>
        /// Удаляет указанное правило доступа (ACL) для файла или директории.
        /// </summary>
        /// <param name="path">Путь к файлу или директории, у которых нужно изменить список контроля доступа.</param>
        /// <param name="accessRule">Правило доступа, которое требуется удалить.</param>
        static public void DeleteAccessRule(string path, FileSystemAccessRule accessRule)
        {
            var security = GetAccessControlList(path);
            security.RemoveAccessRuleSpecific(accessRule);
            SetAccessControlList(path, security);
        }
        static public void EditInheritance(string path, InheritanceAction action)
        {
            var security = GetAccessControlList(path);
            switch (action)
            {
                case InheritanceAction.EnableInheritance: //включить наследование
                    security.SetAccessRuleProtection(false, true);
                    break;

                case InheritanceAction.RemoveInherited: // отключить наследование и ужалитьб права
                    security.SetAccessRuleProtection(true, false);
                    break;

                case InheritanceAction.PreserveAsExplicit: // откл наследование и превартаить унаследованные права в явные
                    security.SetAccessRuleProtection(true, true);
                    break;
            }
            SetAccessControlList(path, security);
        }
        /// <summary>
        /// Идиотский метод
        /// Получает безопасный набор прав из текущих прав
        /// </summary>
        public static FileSystemRights GetSafeRights(FileSystemRights currentRights,
            FileSystemRights safeRights, FileSystemRights dangerousRights)
        {
            //// Если это Full Control, заменяем на безопасные права
            //if (currentRights.HasFlag(FileSystemRights.FullControl))
            //{
            //    return safeRights; // Возвращаем только безопасные права
            //}

            //// Убираем опасные права из текущих
            //var result = currentRights & ~dangerousRights;
            FileSystemRights result = safeRights;
            // Если после удаления опасных прав ничего не осталось, 
            // возвращаем минимальные безопасные права
            if (result == 0)
            {
                return FileSystemRights.Read | FileSystemRights.ReadAndExecute;
            }

            return result;
        }
    }
}
