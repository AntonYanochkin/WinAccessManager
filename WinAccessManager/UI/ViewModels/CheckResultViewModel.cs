using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Threading.Tasks;
using WinAccessManager.Core.Models;
using WinAccessManager.Core.Services;
namespace WinAccessManager.UI.ViewModels
{
    /// <summary>
    /// UI обертка для <see cref="CheckResult"/>
    /// </summary>
    internal partial class CheckResultViewModel : ObservableObject
    {
        private readonly VulnerabilityCheck _model;
        public CheckResultViewModel(VulnerabilityCheck model)
        {
            _model = model ?? throw new ArgumentNullException(nameof(model));

            AffectedRulesInfo = new ObservableCollection<RuleInfo>(GetRuleInfos(_model.VulnerableFileSystemAccessRules));
        }
        public string Description
        {
            get => _model.Description;
        }
        public string Recommendation
        {
            get => _model.Recommendation;
        }
        public string FullPath => _model.FullPath;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(CanFix))]
        private bool isFixed;
        public bool CanFix => !IsFixed && _model.VulnerableFileSystemAccessRules?.Count > 0;


        public ObservableCollection<RuleInfo> AffectedRulesInfo { get; }


        /// <summary>
        /// Команда для исправления уязвимости.
        /// </summary>
        [RelayCommand]
        private async Task FixAsync()
        {
            // здесь можно вызвать анализатор, если он есть
            List<FileSystemAccessRule> fileSystemAccessRules = _model.VulnerableFileSystemAccessRules;
            //Если ты хочешь получить AuthorizationRuleCollection, можешь создать пустой FileSecurity и
            //добавить свои правила туда — тогда он сам создаст AuthorizationRuleCollection
            FileSystemSecurity security;

            if (PermissionService.IsDirectory(_model.FullPath)) security = new DirectorySecurity();
            else security = new FileSecurity();

            foreach (var rule in fileSystemAccessRules)
            {
                security.AddAccessRule(rule);
            }
            AuthorizationRuleCollection authRulesCollection = security.GetAccessRules(true, true, typeof(SecurityIdentifier));
            var result = await Task.Run(() => _model.Analyzer.Fix(_model.FullPath, authRulesCollection));

            // Для примера — просто считаем, что фиксация успешна:
            await Task.Delay(300);
            IsFixed = true;

            // Обновляем модель, чтобы сохранить состояние
            _model.IsFixed = true;
            _model.Description = Description;
            _model.Recommendation = Recommendation;
        }

        public List<RuleInfo> GetRuleInfos(List<FileSystemAccessRule> rules)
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
        public void RefreshRules()
        {
            AffectedRulesInfo.Clear();
            foreach (var r in GetRuleInfos(_model.VulnerableFileSystemAccessRules))
                AffectedRulesInfo.Add(r);
        }
    }

    public class RuleInfo
    {
        public string? AccountName { get; set; }
        public string? Sid { get; set; }
        public string? Rights { get; set; }
    }
}
