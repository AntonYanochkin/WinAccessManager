using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace WinAccessManager.UI.Helpers
{
    public static class IconExtractor
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct SHFILEINFO
        {
            public IntPtr hIcon;
            public int iIcon;
            public uint dwAttributes;

            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
            public string szDisplayName;

            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)]
            public string szTypeName;
        };

        [DllImport("shell32.dll", CharSet = CharSet.Auto)]
        private static extern IntPtr SHGetFileInfo(
            string pszPath,
            uint dwFileAttributes,
            ref SHFILEINFO psfi,
            uint cbFileInfo,
            uint uFlags);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool DestroyIcon(IntPtr hIcon);

        private const uint SHGFI_ICON = 0x000000100;
        private const uint SHGFI_SMALLICON = 0x000000001;
        private const uint SHGFI_LARGEICON = 0x000000000;
        /// <summary>
        /// Получает маленькую иконку, указанного файлом
        /// </summary>
        /// <param name="path">Путь к файлу или папке, для которых требуется иконка</param>
        /// <returns></returns>
        public static ImageSource GetSmallIcon(string path)
        {
            return GetIcon(path, true);
        }

        public static ImageSource GetLargeIcon(string path)
        {
            return GetIcon(path, false);
        }
        /// <summary>
        /// Получает иконку, связанную с указанным файлом или каталогом
        /// </summary>
        /// <param name="path">Путь к файлу или папке, для которых требуется иконка</param>
        /// <param name="small">Если true — возвращается маленькая иконка (16x16), иначе — большая (32x32 и более)</param>
        /// <returns></returns>
        private static ImageSource GetIcon(string path, bool small)
        {
            SHFILEINFO shinfo = new SHFILEINFO();

            uint flags = SHGFI_ICON | (small ? SHGFI_SMALLICON : SHGFI_LARGEICON);

            SHGetFileInfo(path, 0, ref shinfo, (uint)Marshal.SizeOf(shinfo), flags);

            if (shinfo.hIcon == IntPtr.Zero)
                return null;

            var imageSource = Imaging.CreateBitmapSourceFromHIcon(
                shinfo.hIcon,
                Int32Rect.Empty,
                BitmapSizeOptions.FromEmptyOptions());

            // обязательно освобождаем ресурсы!
            DestroyIcon(shinfo.hIcon);

            return imageSource;
        }
    }
}
