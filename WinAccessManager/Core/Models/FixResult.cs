using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.AccessControl;
using System.Text;
using System.Threading.Tasks;
using WinAccessManager.UI.ViewModels;

namespace WinAccessManager.Core.Models
{
    /// <summary>
    /// Результат который возвращает метод <see cref="Analyzers.IVulnerabilityAnalyzer.Fix(string, AuthorizationRuleCollection, VulnerabilityCheck?)"/> из <see cref="Analyzers.IVulnerabilityAnalyzer"/>
    /// </summary>
    class FixResult
    {
        public bool Success { get; set; }
        public string Message { get; set; }
        

        public List<FileSystemAccessRule> UpdatedAcls { get; set; }  // Если нужно вернуть обновлённые ACL
        //Пока нигде не используется
        public FixResult(bool success,string message, List<FileSystemAccessRule> updatedAcls) 
        { 
            this.Success = success;
            this.Message = message; 
            this.UpdatedAcls = updatedAcls;
        }
    }
}
