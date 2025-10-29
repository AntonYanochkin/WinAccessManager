using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace WinAccessManager.Core.Models
{
    /// <summary>
    /// Представляет информацию в удобном виде о конкретном правиле доступа (ACL)
    /// к файлу или каталогу, связанную с обнаруженной уязвимостью. 
    /// </summary>
    public class RuleInfo
    {
        public string? AccountName { get; set; }
        public string? Sid { get; set; }
        public string? Rights { get; set; }
    }
}
