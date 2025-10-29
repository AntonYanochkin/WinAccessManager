using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Threading.Tasks;
using WinAccessManager.Core.Models;

namespace WinAccessManager.Core.Services
{
    static class VulnerabilitiesHelper
    {
        // Расширения, которые считаются исполняемыми по умолчанию
        private static readonly string[] ExecutableExtensions = new[]
        {
            ".exe", ".bat", ".cmd", ".ps1", ".vbs", ".js", ".wsf", ".msi", ".cpl", ".scr"
        };
        public static bool IsExecutable(string path)
        {
            string ext = Path.GetExtension(path).ToLowerInvariant();
            // Уровень 1: по расширению
            if (ExecutableExtensions.Contains(ext))
                return true;

            return false;
        }
        private static bool IsValidPEFile(string path)
        {
            try
            {
                using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read))
                using (BinaryReader reader = new BinaryReader(fs))
                {
                    // Проверка сигнатуры 'MZ'
                    ushort mz = reader.ReadUInt16();
                    if (mz != 0x5A4D) // 'MZ'
                        return false;

                    // Переход к PE-заголовку
                    fs.Seek(0x3C, SeekOrigin.Begin);
                    int peHeaderOffset = reader.ReadInt32();

                    fs.Seek(peHeaderOffset, SeekOrigin.Begin);
                    uint pe = reader.ReadUInt32();

                    return pe == 0x00004550; // 'PE\0\0'
                }
            }
            catch
            {
                return false;
            }
        }
        /// <summary>
        /// Преобразует список <see cref="FileSystemAccessRule"/> в список <see cref="RuleInfo"/>,
        /// использующийся (сейчас) для отображения в отчётах или логах
        /// </summary>
        /// <param name="rules">Список правил доступа к файлу или директории</param>
        /// <returns>Список <see cref="RuleInfo"/> с именами пользователей/групп, SID и правами доступ.</returns>
        public static List<RuleInfo> GetRuleInfos(List<FileSystemAccessRule> rules)
        {
            var result = new List<RuleInfo>();

            foreach (var fsRule in rules)
            {
                string accountName;
                string sid = (fsRule.IdentityReference as SecurityIdentifier
                                        ?? (SecurityIdentifier)fsRule.IdentityReference.Translate(typeof(SecurityIdentifier)))
                                        .Value;

                try
                {
                    // Преобразуем SID в понятное имя пользователя
                    var sidObj = new SecurityIdentifier(sid);
                    var ntAccount = (NTAccount)sidObj.Translate(typeof(NTAccount));
                    accountName = ntAccount.Value;
                }
                catch
                {
                    // Если не удалось разрешить имя (например, SID неизвестен)
                    accountName = "(неизвестный)";
                }

                result.Add(new RuleInfo
                {
                    AccountName = accountName,
                    Sid = sid,
                    Rights = fsRule.FileSystemRights.ToString()
                });
            }

            return result;
        }
        /// <summary>
        /// Проверяет, является ли указанный путь тем же самым, что и базовый, либо вложенным (находится внутри базового каталога)
        /// </summary>
        /// <param name="basePath">Базовый путь, относительно которого выполняется проверка</param>
        /// <param name="targetPath">Целевой путь, который нужно проверить</param>
        /// <returns>true — если <paramref name="targetPath"/> совпадает с <paramref name="basePath"/> 
        /// или находится внутри него (вложенная папка или файл);
        /// false — если путь указывает вне базового каталога</returns>
        public static bool IsSameOrSubPath(string basePath, string targetPath)
        {
            if (string.Equals(basePath, targetPath, StringComparison.OrdinalIgnoreCase))
                return true;

            return targetPath.StartsWith(basePath + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
        }
    }
}
