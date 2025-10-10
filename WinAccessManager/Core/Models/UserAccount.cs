using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace WinAccessManager.Core.Models
{
    public class UserAccount
    {
        public string Name { get; set; }     // Имя: User1, Admin и т.п. 
        public string Sid { get; set; }      // SID
        public bool IsGroup { get; set; }    // true — если это группа
        public string Display => IsGroup ? $"[Группа] {Name} : {Sid}" : $"{Name} : {Sid}";
        public UserAccount(string name, string sid, bool isGroup) 
        { 
            this.IsGroup = isGroup;
            Name = name;    
            Sid = sid;
        }
    }
}
