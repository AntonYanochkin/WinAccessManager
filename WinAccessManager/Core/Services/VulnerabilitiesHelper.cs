using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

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
    }
}
