using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO.Pipes;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using WinAccessManager.Core.Models;
using WinAccessManager.Core.Models.Analyzers;
using WinAccessManager.Core.Models.Reports;
using WinAccessManager.Core.Services;

namespace WinAccessManager.UI.ViewModels
{
    internal partial class MultiFileVulnerabilitiesViewModel : ObservableObject
    {
        private FileSystemVulnerabilityScanner scanner;
        private List<IVulnerabilityAnalyzer> _analyzers = new();
        private CancellationTokenSource _cancellationTokenSource;
        /// <summary>
        /// Хранит <see cref="System.Collections.Generic.KeyValuePair{TKey, TValue}"/>, 
        /// где TKey это путь к файлу, а TValue его тип (<see cref="FileItemType"/>).
        /// </summary>
        public ObservableCollection<KeyValuePair<string, FileItemType>> SelectedItems { get; set; } = new();

        [ObservableProperty]
        private bool _isRecursiveAnalysis;

        [ObservableProperty]
        private bool _isAnalysisRunning = false;

        [ObservableProperty]
        private double _analysisProgress = 0;

        [ObservableProperty]
        private string _analysisStatusText = "";
        //!!!!
        [ObservableProperty]
        private ObservableCollection<FileVulnerabilityReportViewModel> _analysisResults = new();

        // Новые свойства для функции "Исправить все"
        [ObservableProperty]
        private bool _hasVulnerabilities = false;

        [ObservableProperty]
        private bool _areAllVulnerabilitiesFixed = false;

        [ObservableProperty]
        private bool _isFixingAll = false;

        //свойства для выбора анализаторов через чекбоксы
        [ObservableProperty]
        private bool _configFileVulnerabilityAnalyzer;

        [ObservableProperty]
        private bool _excessiveAccessForCommonGroupsVulnerabilityAnalyzer;

        //[ObservableProperty]
        //private bool PublicRootFolderVulnerabilityAnalyzer;

        //[ObservableProperty]
        //private bool RegistryVulnerabilityAnalyzer;

        [ObservableProperty]
        private bool _userTEMPVulnerabilityAnalyzer;

        [ObservableProperty]
        private bool _systemDirectoriesVulnerabilityAnalyzer;

        [ObservableProperty]
        private bool _windowsTempVulnerabilityAnalyzer;
        /// <summary>
        /// Создаёт новый экземпляр модели для анализа уязвимостей 
        /// </summary>
        /// <param name="selectedPaths">Список выбранных файлов или директорий с их типом</param>
        public MultiFileVulnerabilitiesViewModel(List<KeyValuePair<string, FileItemType>>? selectedPaths)
        {

            scanner = new FileSystemVulnerabilityScanner();

            // Подписываемся на события прогресса
            scanner.ProgressChanged += OnProgressChanged;

            if (selectedPaths != null)
            {
                foreach (KeyValuePair<string, FileItemType> path in selectedPaths)
                {
                    SelectedItems.Add(path);
                }
            }

            // Подписываемся на изменения коллекции результатов
            AnalysisResults.CollectionChanged += (s, e) => UpdateVulnerabilitiesStatus();
        }
        /// <summary>
        /// Вызываестя при изменении прогресса анализа и бновляет связанные с интерфейсом свойства (прогресс и статус)
        /// через главный UI-поток с помощью Dispatcher
        /// </summary>
        /// <param name="progress">Текущее значение прогресса анализа</param>
        /// <param name="status">Текстовое описание текущего состояния анализа</param>
        private void OnProgressChanged(int progress, string status)
        {
            // Обновляем UI в главном потоке(обновлять элементы интерфейса можно только из того потока, в котором они были созданы)
            Application.Current.Dispatcher.BeginInvoke(() =>
            {
                AnalysisProgress = progress;
                AnalysisStatusText = status;
            });
        }
        private async Task<List<FileVulnerabilityReport>> AnalyzeNotRecursiveAsync(CancellationToken cancellationToken)
        {
            var report = await scanner.ScanPathsAsync(SelectedItems, recursive: false, cancellationToken);
            //InitializeFixCommandsForReports(report);
            return report;
        }

        private async Task<List<FileVulnerabilityReport>> AnalyzeRecursiveAsync(CancellationToken cancellationToken)
        {
            var report = await scanner.ScanPathsAsync(SelectedItems, recursive: true, cancellationToken);
            //InitializeFixCommandsForReports(report);
            return report;
        }
        /// <summary>
        /// Возвращает общее количество найденных уязвимостей во всех результатах анализа.
        /// </summary>
        /// <remarks>
        /// Метод агрегирует все проверки (<see cref="VulnerabilityCheckViewModel"/>), содержащиеся 
        /// в коллекции <see cref="AnalysisResults"/>, и подсчитывает их общее количество.
        /// Игнорируются результаты, в которых список проверок равен <c>null</c>.
        /// </remarks>
        /// <returns>
        /// Общее количество уязвимостей (число всех элементов в <see cref="VulnerabilityCheck"/>).
        /// </returns>
        private int GetTotalVulnerabilitiesCount()
        {
            return AnalysisResults
                .Where(r => r.Checks != null)
                .SelectMany(r => r.Checks)
                .Count();
        }
        /// <summary>
        /// Возвращает коллекцию уязвимостей, которые можно автоматически исправить.
        /// </summary>
        /// <remarks>
        /// Метод проходит по всем результатам анализа (<see cref="AnalysisResults"/>) и выбирает
        /// только те проверки (<see cref="VulnerabilityCheck"/>), у которых установлены флаги 
        /// <see cref="VulnerabilityCheck.CanFix"/> = <c>true</c> и <see cref="VulnerabilityCheck.IsFixed"/> = <c>false</c>.
        /// </remarks>
        /// <returns>
        /// Перечисление уязвимостей, доступных для автоматического исправления.
        /// </returns>
        private IEnumerable<VulnerabilityCheckViewModel> GetFixableVulnerabilities()
        {
            return AnalysisResults 
                .Where(r => r.Checks != null)
                .SelectMany(r => r.Checks)
                .Where(v => v.CanFix && !v.IsFixed);
        }
        [RelayCommand]
        private async Task FixAllVulnerabilitiesAsync()
        {
            if (IsFixingAll || !HasVulnerabilities) return;

            try
            {
                IsFixingAll = true;
                
                IEnumerable<VulnerabilityCheckViewModel> fixableVulnerabilities = GetFixableVulnerabilities();

                if (!fixableVulnerabilities.Any())
                {
                    MessageBox.Show("Нет уязвимостей, которые можно автоматически исправить", "Информация",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                var result = MessageBox.Show(
                    $"Будет исправлено {fixableVulnerabilities.Count()} уязвимостей. Продолжить?",
                    "Подтверждение",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question);

                if (result != MessageBoxResult.Yes) return;
                //выполняем исправление
                await Task.Run(async () =>
                {
                    Parallel.ForEach(fixableVulnerabilities, vulnerability =>
                    {
                        try
                        {
                            if (vulnerability.CanFix && !vulnerability.IsFixed)
                            {
                                Application.Current.Dispatcher.Invoke(async () =>
                                {
                                    List<FileSystemAccessRule> fileSystemAccessRules = vulnerability.VulnerableFileSystemAccessRules;
                                    //Если ты хочешь получить AuthorizationRuleCollection, можешь создать пустой FileSecurity и
                                    //добавить свои правила туда — тогда он сам создаст AuthorizationRuleCollection
                                    FileSystemSecurity security;

                                    if (PermissionService.IsDirectory(vulnerability.FullPath)) security = new DirectorySecurity();
                                    else security = new FileSecurity();

                                    foreach (var rule in fileSystemAccessRules)
                                        {
                                            security.AddAccessRule(rule);
                                        }
                                    AuthorizationRuleCollection authRulesCollection = security.GetAccessRules(true, true, typeof(SecurityIdentifier));
                                    //vulnerability.Analyzer.Fix( vulnerability.FullPath, authRulesCollection);
                                    await vulnerability.FixCommand.ExecuteAsync(null);
                                    //как только это добавил - появилась надпись о том, что все исправлены,
                                    //на месте "Исправить все уязвимости". Надо обдумать почему
                                    vulnerability.IsFixed = true;

                                });
                            }
                        }
                        catch (Exception ex)
                        {
                            System.Diagnostics.Debug.WriteLine($"Ошибка при исправлении уязвимости: {ex.Message}");
                        }
                    });
                });

                
                UpdateVulnerabilitiesStatus();

                MessageBox.Show("Исправление уязвимостей завершено", "Успех",
                    MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка при исправлении уязвимостей: {ex.Message}", "Ошибка",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                IsFixingAll = false;
            }
        }
        /// <summary>
        /// Обновляет статус уязвимостей на основании текущих результатов анализа.
        /// Устанавливает значения свойств <see cref="HasVulnerabilities"/> и <see cref="AreAllVulnerabilitiesFixed"/> 
        /// </summary>
        private void UpdateVulnerabilitiesStatus()
        {
            HasVulnerabilities = AnalysisResults.Any(r => r.Checks?.Any() == true);

            if (HasVulnerabilities)
            {
                //Собираю все проверки в одну коллекцию
                IEnumerable<VulnerabilityCheckViewModel> allVulnerabilities = AnalysisResults
                    .Where(r => r.Checks != null)
                    .SelectMany(r => r.Checks);
                //если уязвимости есть и все они помечены как IsFixed, тогда AreAllVulnerabilitiesFixed = true
                AreAllVulnerabilitiesFixed = allVulnerabilities.Any() && allVulnerabilities.All(v => v.IsFixed);
            }
            else
            {
                AreAllVulnerabilitiesFixed = false;
            }
        }
        
        [RelayCommand]
        private void StopAnalysis()
        {
            _cancellationTokenSource?.Cancel();
            AnalysisStatusText = "Останавливаем анализ...";
        }
        /// <summary>
        /// Очищает результаты анализа
        /// </summary>
        [RelayCommand]
        private void ClearResults()
        {
            if (IsAnalysisRunning)
            {
                MessageBox.Show("Нельзя очистить результаты во время выполнения анализа", "Предупреждение",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            AnalysisResults.Clear();
            AnalysisProgress = 0;
            AnalysisStatusText = "";
            AreAllVulnerabilitiesFixed = false;
        }
        [RelayCommand]
        private async Task StartAnalysisAsync()
        {
            if (IsAnalysisRunning) return;

            try
            {
                IsAnalysisRunning = true;
                AnalysisProgress = 0;
                AnalysisStatusText = "Начинаем анализ...";
                AnalysisResults.Clear();

                // Сбрасываем статус исправлений
                AreAllVulnerabilitiesFixed = false;

                // Создаем новый токен отмены
                _cancellationTokenSource = new CancellationTokenSource();

                List<FileVulnerabilityReport> report;

                //Задаю анализаторы который scanner будет использовать
                _analyzers.Clear();

                //if (ConfigFileVulnerabilityAnalyzer)
                //    _analyzers.Add(new ConfigFileVulnerabilityAnalyzer());

                if (ExcessiveAccessForCommonGroupsVulnerabilityAnalyzer)
                    _analyzers.Add(new ExcessiveAccessForCommonGroupsVulnerabilityAnalyzer());

                // if (PublicRootFolderVulnerabilityAnalyzer)
                //     _analyzers.Add(new PublicRootFolderVulnerabilityAnalyzer());

                // if (RegistryVulnerabilityAnalyzer)
                //     _analyzers.Add(new RegistryVulnerabilityAnalyzer());

                if (UserTEMPVulnerabilityAnalyzer)
                    _analyzers.Add(new UserTEMPVulnerabilityAnalyzer());

                if (SystemDirectoriesVulnerabilityAnalyzer)
                    _analyzers.Add(new SystemDirectoriesVulnerabilityAnalyzer());

                if (WindowsTempVulnerabilityAnalyzer)
                    _analyzers.Add(new WindowsTempVulnerabilityAnalyzer());

                //if (PEVulnerabilityAnalyzer)
                //    _analyzers.Add(new PEVulnerabilityAnalyzer());

                scanner.SetAnalyzers(_analyzers);

                if (IsRecursiveAnalysis)
                {
                    report = await AnalyzeRecursiveAsync(_cancellationTokenSource.Token);
                }
                else
                {
                    report = await AnalyzeNotRecursiveAsync(_cancellationTokenSource.Token);
                }

                // Обновляем UI в главном потоке
                Application.Current.Dispatcher.Invoke(() =>
                {
                    foreach (var item in report)
                    {
                        AnalysisResults.Add(new FileVulnerabilityReportViewModel(item));
                    }
                });

                AnalysisStatusText = $"Анализ завершен. Найдено уязвимостей: {GetTotalVulnerabilitiesCount()}";
                AnalysisProgress = 100;
            }
            catch (OperationCanceledException)
            {
                AnalysisStatusText = "Анализ отменен пользователем";
                AnalysisProgress = 0;
            }
            catch (Exception ex)
            {
                AnalysisStatusText = $"Ошибка при анализе: {ex.Message}";
                MessageBox.Show($"Ошибка при анализе: {ex.Message}", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                IsAnalysisRunning = false;
                _cancellationTokenSource?.Dispose();
                _cancellationTokenSource = null;
            }
        }
        [RelayCommand]
        private async Task SaveReportAsync()
        {
            if (AnalysisResults.Count == 0)
            {
                MessageBox.Show("Нет данных для сохранения", "Информация",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            // Диалог выбора формата и пути
            var saveFileDialog = new Microsoft.Win32.SaveFileDialog
            {
                Title = "Сохранить отчет",
                Filter = "CSV файлы (*.csv)|*.csv|PDF файлы (*.pdf)|*.pdf|txt файлы(*.txt)|*.txt",
                FileName = "vulnerability_report"
            };

            if (saveFileDialog.ShowDialog() != true)
                return;
            try
            {
                string filePath = saveFileDialog.FileName;
                string extension = System.IO.Path.GetExtension(filePath).ToLower();

                await Task.Run(() =>
                {

                    List<FileVulnerabilityReport> reports = new List<FileVulnerabilityReport>();
                    foreach (var vm in AnalysisResults)
                    {
                        reports.Add(vm.Model);
                    }

                    switch (extension)
                    {
                        case ".txt":
                            ReportService.GenerateTextReport(reports, filePath);
                            break;
                        case ".csv":
                            ReportService.GenerateCsvReport(reports, filePath);
                            break;
                        case ".pdf":
                            ReportService.GeneratePdfReport(reports, filePath);
                            break;
                        default:
                            throw new NotSupportedException($"Неподдерживаемый формат файла: {extension}");
                    }
                });

                MessageBox.Show("Отчет успешно сохранен", "Успех",
                    MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка при сохранении отчета: {ex.Message}", "Ошибка",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}
