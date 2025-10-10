using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;

namespace WinAccessManager.Core.Services
{
    internal class InheritanceHelper
    {
        //// Тип источника наследования
        //[StructLayout(LayoutKind.Sequential)]
        //struct INHERITED_FROMW
        //{
        //    public int GenerationGap;
        //    [MarshalAs(UnmanagedType.LPWStr)]
        //    public string AncestorName;
        //}

        //// P/Invoke сигнатура GetInheritanceSourceW
        //[DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        //static extern uint GetInheritanceSourceW(
        //    string pObjectName,
        //    uint ObjectType,
        //    byte[] SecurityDescriptor,
        //    bool IsContainer,
        //    IntPtr[] pObjectClassGuids,
        //    uint GuidCount,
        //    IntPtr pAcl,
        //    IntPtr pfnArray,
        //    ref GenericMapping pGenericMapping,
        //    [Out] INHERITED_FROMW[] pInheritArray
        //);

        //// GenericMapping нужен для корректного преобразования прав
        //[StructLayout(LayoutKind.Sequential)]
        //struct GenericMapping
        //{
        //    public uint GenericRead;
        //    public uint GenericWrite;
        //    public uint GenericExecute;
        //    public uint GenericAll;
        //}

        //public static string? GetAceInheritanceSource(FileSystemAccessRule targetRule, string path)
        //{
        //    // Шаги:
        //    // 1. Получить RawSecurityDescriptor файла/папки (File.GetAccessControl).
        //    // 2. Преобразовать в self-relative бинарный SecurityDescriptor.
        //    // 3. Извлечь ACL и вызвать GetInheritanceSourceW.
        //    // 4. Пройтись по INHERITED_FROMW[] и найти тот, что относится к твоему ACE.

        //    // ⚠️ Здесь код будет длинный — реально надо маршалить SID, SD и ACL.
        //    // Я оставил каркас, чтобы показать структуру вызова.
        //    // Готового метода «из коробки» в C# нет.

        //    throw new NotImplementedException("Нужно реализовать маршаллинг ACL + вызов GetInheritanceSourceW.");
        //} 
        // --- WinAPI related constants & structs ---
        enum SE_OBJECT_TYPE : uint
        {
            SE_UNKNOWN_OBJECT_TYPE = 0,
            SE_FILE_OBJECT = 1,
            SE_SERVICE = 2,
            SE_PRINTER = 3,
            SE_REGISTRY_KEY = 4,
            SE_LMSHARE = 5,
            SE_KERNEL_OBJECT = 6,
            SE_WINDOW_OBJECT = 7,
            SE_DS_OBJECT = 8,
            SE_DS_OBJECT_ALL = 9
        }

        [Flags]
        enum SECURITY_INFORMATION : uint
        {
            OWNER_SECURITY_INFORMATION = 0x00000001,
            GROUP_SECURITY_INFORMATION = 0x00000002,
            DACL_SECURITY_INFORMATION = 0x00000004,
            SACL_SECURITY_INFORMATION = 0x00000008
        }

        [StructLayout(LayoutKind.Sequential)]
        struct GENERIC_MAPPING
        {
            public uint GenericRead;
            public uint GenericWrite;
            public uint GenericExecute;
            public uint GenericAll;
        }

        // We'll read this struct from unmanaged memory: GenerationGap (int) + pointer to LPWSTR
        [StructLayout(LayoutKind.Sequential)]
        struct INHERITED_FROMW
        {
            public int GenerationGap;
            public IntPtr AncestorName; // LPWSTR
        }

        // P/Invoke GetInheritanceSourceW: pInheritArray as IntPtr (caller allocates)
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern uint GetInheritanceSourceW(
            string pObjectName,
            SE_OBJECT_TYPE ObjectType,
            SECURITY_INFORMATION SecurityInfo,
            [MarshalAs(UnmanagedType.Bool)] bool Container,
            IntPtr pObjectClassGuids,
            uint GuidCount,
            IntPtr pAcl,
            IntPtr pfnArray,
            ref GENERIC_MAPPING pGenericMapping,
            IntPtr pInheritArray // caller allocated buffer of INHERITED_FROMW structs
        );

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
        static extern void FreeInheritedFromArray(IntPtr pInheritArray, uint AceCnt);

        // --- helper method: main API exposed to caller ---
        /// <summary>
        /// Возвращает имя объекта (строку пути), от которого пришло унаследованное ACE соответствующее targetRule для path.
        /// Если ACE не унаследовано (или не найдено) — возвращает null.
        /// </summary>
        public static string? GetAceInheritanceSource(FileSystemAccessRule targetRule, string path)
        {
            if (targetRule == null) throw new ArgumentNullException(nameof(targetRule));
            if (string.IsNullOrEmpty(path)) throw new ArgumentNullException(nameof(path));

            bool isDirectory = Directory.Exists(path);
            bool isFile = File.Exists(path);
            if (!isDirectory && !isFile)
                throw new FileNotFoundException("Path not found", path);

            // Получаем FileSystemSecurity (File или Directory)
            FileSystemSecurity fsSecurity = isDirectory
                ? (FileSystemSecurity) new DirectoryInfo(path).GetAccessControl()
                : new FileInfo(path).GetAccessControl();

            // Собираем коллекцию ACEs (в том порядке, в котором они стоят в ACL)
            AuthorizationRuleCollection rules = fsSecurity.GetAccessRules(true, true, typeof(SecurityIdentifier));

            // Найдём индекс ACE, соответствующий targetRule (приближённое сравнение по ключевым полям)
            int aceIndex = -1;
            int idx = 0;
            foreach (FileSystemAccessRule r in rules)
            {
                if (IsSameRule(r, targetRule))
                {
                    aceIndex = idx;
                    break;
                }
                idx++;
            }

            if (aceIndex < 0)
                throw new InvalidOperationException("Не удалось найти совпадающий ACE в ACL для указанного targetRule.");

            // Получаем self-relative бинарную форму SD через SDDL -> RawSecurityDescriptor -> Binary
            string sddl = fsSecurity.GetSecurityDescriptorSddlForm(AccessControlSections.All)
                ?? throw new InvalidOperationException("Не удалось получить SDDL для security descriptor.");
            var rawSd = new RawSecurityDescriptor(sddl);

            byte[] sdBinary = new byte[rawSd.BinaryLength];
            rawSd.GetBinaryForm(sdBinary, 0);

            IntPtr sdBuffer = IntPtr.Zero;
            IntPtr pAcl = IntPtr.Zero;
            IntPtr pInheritedArray = IntPtr.Zero;
            try
            {
                // Копируем бинарный SD в неуправляемую память
                sdBuffer = Marshal.AllocHGlobal(sdBinary.Length);
                Marshal.Copy(sdBinary, 0, sdBuffer, sdBinary.Length);

                // В self-relative SECURITY_DESCRIPTOR структура см. документацию:
                // offsets: Owner (DWORD at offset 4), Group (offset 8), Sacl (offset 12), Dacl (offset 16)
                // читаем DWORD (UInt32) по смещению 16
                int daclOffset = Marshal.ReadInt32(sdBuffer, 16);
                if (daclOffset == 0)
                {
                    // Нет DACL — значит нет ACE
                    return null;
                }

                pAcl = IntPtr.Add(sdBuffer, daclOffset);

                // Узнаём число ACE в ACL: ACL layout -> AceCount находится в WORD/USHORT по смещению 4 (от начала ACL)
                // Marshal.ReadInt16 доступен
                int aceCount = (int)Marshal.ReadInt16(pAcl, 4);
                if (aceCount <= 0)
                {
                    return null;
                }

                // Подготовим массив INHERITED_FROMW в неуправляемой памяти
                int structSize = Marshal.SizeOf<INHERITED_FROMW>();
                IntPtr inheritArrayPtr = Marshal.AllocHGlobal(structSize * aceCount);
                // обнулим
                Span<byte> zeroSpan = new Span<byte>(new byte[structSize * aceCount]);
                Marshal.Copy(zeroSpan.ToArray(), 0, inheritArrayPtr, structSize * aceCount);
                pInheritedArray = inheritArrayPtr;

                // GenericMapping для файловой системы (стандартные значения)
                var gm = new GENERIC_MAPPING
                {
                    GenericRead = 0x120089,    // FILE_GENERIC_READ
                    GenericWrite = 0x120116,   // FILE_GENERIC_WRITE
                    GenericExecute = 0x1200A0, // FILE_GENERIC_EXECUTE
                    GenericAll = 0x1F01FF      // FILE_ALL_ACCESS
                };

                // Вызов GetInheritanceSourceW
                uint res = GetInheritanceSourceW(
                    path,
                    SE_OBJECT_TYPE.SE_FILE_OBJECT,
                    SECURITY_INFORMATION.DACL_SECURITY_INFORMATION,
                    isDirectory,          // Container = true for directories
                    IntPtr.Zero,          // pObjectClassGuids
                    0,                    // GuidCount
                    pAcl,                 // pointer to ACL inside SD
                    IntPtr.Zero,          // pfnArray (reserved)
                    ref gm,
                    pInheritedArray       // pointer на массив INHERITED_FROMW
                );

                if (res != 0)
                {
                    // error
                    throw new Win32Exception((int)res, "GetInheritanceSourceW failed");
                }

                // Прочитаем массив INHERITED_FROMW и достанем имя для нужного индекса
                string? ancestorName = null;
                for (int i = 0; i < aceCount; i++)
                {
                    IntPtr itemPtr = IntPtr.Add(pInheritedArray, i * structSize);
                    INHERITED_FROMW item = Marshal.PtrToStructure<INHERITED_FROMW>(itemPtr);

                    string? name = item.AncestorName == IntPtr.Zero
                        ? null
                        : Marshal.PtrToStringUni(item.AncestorName);

                    if (i == aceIndex)
                    {
                        ancestorName = name;
                        break;
                    }
                }

                // Освобождаем память, выделенную GetInheritanceSourceW через FreeInheritedFromArray
                FreeInheritedFromArray(pInheritedArray, (uint)aceCount);

                return ancestorName;
            }
            finally
            {
                if (pInheritedArray != IntPtr.Zero)
                {
                    // FreeInheritedFromArray уже вызван в основном пути; но на всякий случай освобождаем выделенную память
                    Marshal.FreeHGlobal(pInheritedArray);
                }
                if (sdBuffer != IntPtr.Zero)
                {
                    Marshal.FreeHGlobal(sdBuffer);
                }
            }
        }

        // Простая функция сравнения правил — сравнением ключевых свойств
        static bool IsSameRule(FileSystemAccessRule a, FileSystemAccessRule b)
        {
            if (a == null || b == null) return false;
            if (!string.Equals(a.IdentityReference?.Value, b.IdentityReference?.Value, StringComparison.OrdinalIgnoreCase)) return false;
            if (a.FileSystemRights != b.FileSystemRights) return false;
            if (a.AccessControlType != b.AccessControlType) return false;
            if (a.InheritanceFlags != b.InheritanceFlags) return false;
            if (a.PropagationFlags != b.PropagationFlags) return false;
            return true;
        }
    }
}
