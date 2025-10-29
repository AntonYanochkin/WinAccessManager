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

        /// <summary>
        /// Вычисляет эффективные права доступа пользователя или группы на указанный файл или каталог.
        /// Использует DACL и Win32 API для точного определения разрешений.
        /// </summary>
        /// <param name="path">Путь к файлу или директории.</param>
        /// <param name="sidString">SID пользователя или группы в виде строки.</param>
        /// <returns>Фактические права доступа в виде <see cref="FileSystemRights"/></returns>
        /// <exception cref="FileNotFoundException">Если файл или каталог не найден.</exception>
        /// <exception cref="Win32Exception">Если Win32 API возвращает ошибку при вычислении прав.</exception>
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
    }
}
