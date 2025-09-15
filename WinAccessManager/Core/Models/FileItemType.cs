using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace WinAccessManager.Core.Models
{
    public enum FileItemType
    {
        File,
        Directory,
        Drive,
        Computer,
        SymbolicLink,// Символическая ссылка
        HardLink    // Жёсткая ссылка
    }
}
