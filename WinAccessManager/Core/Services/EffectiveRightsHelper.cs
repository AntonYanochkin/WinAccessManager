using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using File = System.IO.File;
namespace WinAccessManager.Core.Services
{
    internal class EffectiveRightsHelper
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct TRUSTEE
        {
            public IntPtr pMultipleTrustee;
            public int MultipleTrusteeOperation;
            public int TrusteeForm;
            public int TrusteeType;
            public IntPtr ptstrName;
        }
        //   https://learn.microsoft.com/en-us/windows/win32/api/aclapi/nf-aclapi-geteffectiverightsfromacla

        [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern uint GetEffectiveRightsFromAcl(
            IntPtr pAcl,
            ref TRUSTEE pTrustee,
            out uint pAccessRights);


        public static FileSystemRights GetEffectiveRights(string path, string sidString)
        {
            if (!File.Exists(path) && !Directory.Exists(path))
                throw new FileNotFoundException($"Файл или каталог не найден: {path}");

            var security = PermissionService.GetAccessControlList(path);
            var raw = security.GetSecurityDescriptorBinaryForm();
            var descriptor = new RawSecurityDescriptor(raw, 0);
            RawAcl dacl = descriptor.DiscretionaryAcl;

            // Marshal RawAcl to memory
            byte[] daclBinary = new byte[dacl.BinaryLength];
            dacl.GetBinaryForm(daclBinary, 0);
            IntPtr daclPtr = Marshal.AllocHGlobal(daclBinary.Length);
            Marshal.Copy(daclBinary, 0, daclPtr, daclBinary.Length);

            // Marshal SID to memory
            var sid = new SecurityIdentifier(sidString);
            byte[] sidBytes = new byte[sid.BinaryLength];
            sid.GetBinaryForm(sidBytes, 0);
            IntPtr sidPtr = Marshal.AllocHGlobal(sidBytes.Length);
            Marshal.Copy(sidBytes, 0, sidPtr, sidBytes.Length);

            var trustee = new TRUSTEE
            {
                pMultipleTrustee = IntPtr.Zero,
                MultipleTrusteeOperation = 0,
                TrusteeForm = 0, // TRUSTEE_IS_SID
                TrusteeType = 1, // TRUSTEE_IS_USER (или GROUP, если нужно)
                ptstrName = sidPtr
            };
            //Debug.WriteLine($"DACL Length: {daclBinary.Length}");
            //Debug.WriteLine($"SID: {sid.Value}");
            try
            {
                uint accessMask;
                uint result = GetEffectiveRightsFromAcl(daclPtr, ref trustee, out accessMask);
                if (result != 0)
                {
                    Debug.WriteLine($"Win32 Error Code: {result} - {new Win32Exception((int)result).Message}");
                    throw new Win32Exception((int)result);
                }
                return (FileSystemRights)accessMask;
            }
            finally
            {
                Marshal.FreeHGlobal(daclPtr);
                Marshal.FreeHGlobal(sidPtr);
            }
        }
        //    private static FileSystemSecurity GetSecurity(string path)
        //    {
        //        return File.GetAttributes(path).HasFlag(FileAttributes.Directory)
        //            ? new DirectoryInfo(path).GetAccessControl()
        //            : new FileInfo(path).GetAccessControl();
        //    }
        //    //https://stackoverflow.com/questions/9581501/gettokeninformation-with-tokengroups

        //    [DllImport("Netapi32.dll", SetLastError = true)]
        //    public extern static int NetUserGetLocalGroups([MarshalAs(UnmanagedType.LPWStr)] string servername,
        //        [MarshalAs(UnmanagedType.LPWStr)] string username,
        //        int level,
        //        int flags,
        //        out IntPtr bufptr,
        //        UInt32 prefmaxlen,
        //        out int entriesread,
        //        out int totalentries);
        //    [DllImport("Netapi32.dll")]
        //    public static extern int NetApiBufferFree(IntPtr Buffer);

        //    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        //    public struct LOCALGROUP_USERS_INFO_0
        //    {
        //        public string name;
        //    }

        //    static public List<string> GetUserGroups(string username, out bool isError)
        //    {
        //        isError = false;

        //        IntPtr buffer = IntPtr.Zero;
        //        int entriesRead, totalEntries;

        //        const uint MAX_PREFERRED_LENGTH = 0xFFFFFFFF;
        //        const int LG_INCLUDE_INDIRECT = 0x0001;

        //        List<string> groupNames = new List<string>();

        //        try
        //        {
        //            int result = NetUserGetLocalGroups(
        //                null,               // локальный компьютер
        //                username,
        //                0,                  // уровень информации: 0 — только имена групп
        //                LG_INCLUDE_INDIRECT,
        //                out buffer,
        //                MAX_PREFERRED_LENGTH,
        //                out entriesRead,
        //                out totalEntries
        //            );

        //            if (result != 0)
        //            {
        //                isError = true;
        //                return groupNames;
        //            }

        //            int structSize = Marshal.SizeOf(typeof(LOCALGROUP_USERS_INFO_0));
        //            for (int i = 0; i < entriesRead; i++)
        //            {
        //                IntPtr itemPtr = IntPtr.Add(buffer, i * structSize);
        //                var groupInfo = Marshal.PtrToStructure<LOCALGROUP_USERS_INFO_0>(itemPtr);
        //                groupNames.Add(groupInfo.name);
        //            }
        //            return groupNames;
        //        }
        //        finally
        //        {
        //            NetApiBufferFree(buffer);
        //        }
        //    }
        //    public static string GetNameFromSid(string sid)
        //    {
        //        try
        //        {
        //            var sidObj = new SecurityIdentifier(sid);
        //            Console.WriteLine($"SID объект: {sidObj.Value}");

        //            var account = sidObj.Translate(typeof(NTAccount)) as NTAccount;
        //            if (account == null)
        //            {
        //                Console.WriteLine("NTAccount оказался null");
        //                return "[не удалось преобразовать SID]";
        //            }

        //            Console.WriteLine($"NTAccount.Value: {account.Value}");
        //            return account.Value;
        //        }
        //        catch (IdentityNotMappedException ex)
        //        {
        //            Console.WriteLine($"IdentityNotMappedException: {ex.Message}");
        //            return "[не сопоставлено]";
        //        }
        //        catch (Exception ex)
        //        {
        //            Console.WriteLine($"Общее исключение: {ex}");
        //            return "[ошибка]";
        //        }
        //    }
        //    static public List<string> GetUserGroupsByIdentity(string username, out bool isError)
        //    {
        //        isError = false;
        //        List<string> result = new List<string>();

        //        try
        //        {
        //            // Получаем токен пользователя (WindowsIdentity)
        //            var identity = new WindowsIdentity(username);

        //            // Перебираем группы из токена
        //            foreach (var sid in identity.Groups)
        //            {
        //                try
        //                {
        //                    var account = sid.Translate(typeof(NTAccount)).ToString();
        //                    result.Add(account);
        //                }
        //                catch
        //                {
        //                    // Если не удаётся перевести в имя — сохраняем SID
        //                    result.Add(sid.Value);
        //                }
        //            }

        //            // Также добавляем саму учетную запись пользователя (как минимум SID)
        //            try
        //            {
        //                var userAccount = identity.User.Translate(typeof(NTAccount)).ToString();
        //                if (!result.Contains(userAccount))
        //                    result.Add(userAccount);
        //            }
        //            catch
        //            {
        //                result.Add(identity.User.Value);
        //            }
        //        }
        //        catch (Exception ex)
        //        {
        //            isError = true;
        //            result.Add($"Ошибка получения групп: {ex.Message}");
        //        }

        //        return result;
        //    }
        //    // Определяем, что считается Full Control
        //    private static readonly FileSystemRights FULL_CONTROL_COMBINATION =
        //        FileSystemRights.FullControl | FileSystemRights.Modify | FileSystemRights.ReadAndExecute |
        //        FileSystemRights.Read | FileSystemRights.Write;

        //    /// <summary>
        //    /// Определяет, эквивалентен ли указанный набор прав NTFS полному доступу (Full Control).
        //    /// Проверяет как прямое указание FileSystemRights.FullControl, так и комбинацию ключевых прав,
        //    /// которые вместе дают полный контроль над объектом.
        //    /// </summary>
        //    /// <param name="rights">Набор прав FileSystemRights для проверки.</param>
        //    /// <returns>
        //    /// Возвращает true, если права эквивалентны Full Control, иначе false.
        //    /// </returns>
        //    public static bool IsFullControl(FileSystemRights rights)
        //    {
        //        // Проверяем прямое указание FullControl
        //        if ((rights & FileSystemRights.FullControl) == FileSystemRights.FullControl)
        //            return true;

        //        // Проверяем комбинацию прав, эквивалентную FullControl
        //        var criticalRights = FileSystemRights.Delete |
        //                           FileSystemRights.ChangePermissions |
        //                           FileSystemRights.TakeOwnership |
        //                           FileSystemRights.WriteData |
        //                           FileSystemRights.WriteAttributes |
        //                           FileSystemRights.WriteExtendedAttributes;

        //        return (rights & criticalRights) == criticalRights;
        //    }

        //    /// <summary>
        //    /// Получает безопасный набор прав из текущих прав
        //    /// </summary>
        //    public static FileSystemRights GetSafeRights(FileSystemRights currentRights,
        //        FileSystemRights safeRights, FileSystemRights dangerousRights)
        //    {
        //        // Если это Full Control, заменяем на безопасные права
        //        if (IsFullControl(currentRights))
        //        {
        //            return safeRights; // Возвращаем только безопасные права
        //        }

        //        // Убираем опасные права из текущих
        //        var result = currentRights & ~dangerousRights;

        //        // Если после удаления опасных прав ничего не осталось, 
        //        // возвращаем минимальные безопасные права
        //        if (result == 0)
        //        {
        //            return FileSystemRights.Read | FileSystemRights.ReadAndExecute;
        //        }

        //        return result;
        //    }

        //    /// <summary>
        //    /// Проверяет, содержит ли набор прав опасные разрешения
        //    /// </summary>
        //    public static bool HasDangerousRights(FileSystemRights rights, FileSystemRights dangerousRights)
        //    {
        //        // Специальная проверка для Full Control
        //        if (IsFullControl(rights))
        //            return true;

        //        // Обычная проверка на пересечение с опасными правами
        //        return (rights & dangerousRights) != 0;
        //    }
    }
}
