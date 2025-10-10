using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.AccessControl;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Xml.Linq;
using WinAccessManager.Core.Models;
using WinAccessManager.Core.Services;
using WinAccessManager.UI.Views;

namespace WinAccessManager.UI.ViewModels
{
    public partial class FileItemViewModel : ObservableObject
    {
        // --------------------
        // Приватные поля
        // --------------------
        private bool _isLoaded = false; // Проверяем, загружены ли дети
        private readonly FileExplorerViewModel _parentViewModel;

        // --------------------
        // Observable свойства
        // --------------------
        [ObservableProperty]
        private bool _isExpanded;
        [ObservableProperty]
        private bool _isSelected;
        [ObservableProperty]
        private bool _isChecked;

        [ObservableProperty]
        public string _ownerName;
        [ObservableProperty]
        public string _ownerSid;

        [ObservableProperty]
        public string _name;
        [ObservableProperty]
        public long _size;
        [ObservableProperty]
        public ImageSource _icon;
        // --------------------
        // Публичные свойства
        // --------------------
        public bool HasDummyChild { get; set; }
        public DateTime ModifiedDate { get; set; }
        public FileItemType Type { get; set; }
        public string FullPath { get; set; }  // Полный путь к файлу/папке
        public ObservableCollection<FileItemViewModel> Children { get; set; } = new();


        // --------------------
        // Конструкторы
        // --------------------
        /// <summary>
        /// Конструктор со всеми полями - нужен для создания FileItemViewModel'ов
        /// </summary>
        /// <param name="fileExplorerViewModel">ViewModel проводника файлов</param>
        /// <param name="isExpanded">Флаг: развернут ли элемент узла.</param>
        /// <param name="hasDummyChild">Флаг: наличие дочернего элемента-заглушки</param>
        /// <param name="name">Отображаемое имя узла</param>
        /// <param name="size">Размер в КБ</param>
        /// <param name="modifiedDate">Дата последнего изменения</param>
        /// <param name="type">Тип элемента (enum FileItemType)</param>
        /// <param name="fullPath">Полный путь к директории или файлу</param>
        public FileItemViewModel(FileExplorerViewModel fileExplorerViewModel, bool isExpanded, bool hasDummyChild, string name, long size, DateTime modifiedDate, FileItemType type, string fullPath)
        {
            _parentViewModel = fileExplorerViewModel;
            Type = type;
            IsExpanded = isExpanded;
            HasDummyChild = hasDummyChild;
            Name = name;
            Size = size;
            ModifiedDate = modifiedDate;
            FullPath = fullPath;
            (OwnerName, OwnerSid) = PermissionService.GetOwner(fullPath);
            IsChecked = false; 

            Icon = Helpers.IconExtractor.GetSmallIcon(fullPath);
        }
        /// <summary>
        /// Этот констурктор для TreeView
        /// Используется только для ленивой загрузки — чтобы не подгружать лишние данные
        /// </summary>
        /// <param name="fileExplorerViewModel">ViewModel проводника файлов</param>
        /// <param name="name">Отображаемое имя узла</param>
        /// <param name="fullPath">Полный путь к директории или файлу</param>
        public FileItemViewModel(FileExplorerViewModel fileExplorerViewModel, string name, string fullPath)
        {
            _parentViewModel = fileExplorerViewModel;
            Name = name;
            FullPath = fullPath;
            IsChecked = false; 
        }

        // --------------------
        // Методы измененияя состояния
        // --------------------
        /// <summary>
        /// Обработчик изменения состояния чекбокса элемента
        /// Добавляет или удаляет элемент из списка выбранных в FileExplorerViewModel
        /// </summary>
        /// <param name="value">
        /// Новое состояние чекбокса: 
        /// <c>true</c> — элемент отмечен и добавляется в выборку; 
        /// <c>false</c> — элемент снимается с отметки и удаляется из выборки.
        /// </param>
        partial void OnIsCheckedChanged(bool value)
        {
            if (value)
            {
                // Добавляем элемент к выбранным
                _parentViewModel.AddToSelection(this);
            }
            else
            {
                // Удаляем элемент из выбранных
                _parentViewModel.RemoveFromSelection(this);
            }
        }
        /// <summary>
        /// Обработчик клика по элементу в UI
        /// </summary>
        /// <param name="value"></param>
        partial void OnIsSelectedChanging(bool value)
        {
            if (value)
            {
                if (this.Type == FileItemType.File)
                {
                    return;
                }
                // Для корневого элемента "Мой компьютер" показываем список дисков
                if (this.Type == FileItemType.Computer)
                {
                    LoadDrivesListAsync(); // Загружаем диски в ListView
                    ChangePathInFileExplorerViewModel(""); //Это не загрузит диски в ListView ибо в FileExplorerViewModelне будет вызван LoadDrives
                    //проверь почему
                    return;
                }
                // Для дисков и папок показываем их содержимое
                if (this.Type == FileItemType.Drive || this.Type == FileItemType.Directory)
                {
                    ChangePathInFileExplorerViewModel(this.FullPath);
                    LoadFilesListAsync(this.FullPath);
                }
            }
        }
        /// <summary>
        /// Обработчик развертывания элемента в UI
        /// При первом открытии узла запускает асинхронную загрузку дочерних элементов.
        /// </summary>
        /// <param name="value"></param>
        partial void OnIsExpandedChanged(bool value)
        {
            if (value && !_isLoaded)
            {
                //if (HasDummyChild ) Children.RemoveAt(0);
                _ = LoadChildrenAsync();
            }
        }
        


        // --------------------
        // Методы загрузки 
        // --------------------
        /// <summary>
        /// Загружает дочерние директории и файлы по указаному пути.
        /// Передает список загруженых элементов в FileExplorerViewModel
        /// для отображения этого списка в ListView
        /// </summary>
        /// <param name="path">Полный путь элемента детей которого надо загрузить</param>
        private async void LoadFilesListAsync(string path)
        {
            if (this.Type == FileItemType.File) return;
            var files = await LoadFilesListInCurrentFolderAsync(path);
            _parentViewModel.FilesListInCurrentTreeView = files;
        }

        /// <summary>
        /// Загружает диски.
        /// Передает список загруженых дисков в FileExplorerViewModel
        /// для отображения этого списка в ListView
        /// </summary>
        private async void LoadDrivesListAsync()
        {
            var drivesList = await LoadDrives();
            _parentViewModel.FilesListInCurrentTreeView = drivesList;
        }

        /// <summary>
        /// Загружает все доступные диски
        /// </summary>
        /// <returns></returns>
        // FileItemViewModel с Fullpath="Мой компьютер" не существует в ОС - пришлось сделать этот метод
        //чтобы при нажатии на FileItemViewModel Мой компьютер" в ListView выводились диски
        private async Task<ObservableCollection<FileItemViewModel>> LoadDrives()
        {
            await Task.Delay(50); // задержка для стабильности
            ObservableCollection<FileItemViewModel> list = new();

            // Получаем все доступные диски
            foreach (var drive in DriveInfo.GetDrives())
            {
                FileItemViewModel driveItem = new FileItemViewModel(
                    fileExplorerViewModel: _parentViewModel,
                    isExpanded: false,
                    hasDummyChild: false, // для ListView не нужна заглушка
                    name: $"{drive.Name}",
                    size: drive.IsReady ? drive.TotalSize : 0,
                    modifiedDate: DateTime.MinValue,
                    type: FileItemType.Drive,
                    fullPath: drive.RootDirectory.FullName
                );

                list.Add(driveItem);
            }

            return list;
        }
        /// <summary>
        /// Загружает дочерние элменты FileIteViewModel'а 
        /// Срабатывает при раскрытии элемента TreeView в UI 
        /// или нажатии на элемент в ListView(через FileExplorerViewModel.FindAndSelectByPath())
        /// </summary>
        /// <returns></returns>
        //Метод для TreeView 
        public async Task LoadChildrenAsync()
        {
            // Для типа Computer дети уже загружены при создании (диски)
            if (Type == FileItemType.Computer)
            {
                _isLoaded = true;
                return;
            }

            // Для дисков и папок загружаем как обычно
            if (HasDummyChild && Children.Count == 1)
                Children.Clear();

            await Task.Delay(15); // задержка чтобы предотвратить двойное нажатие

            try
            {
                // Для дисков проверяем готовность
                if (Type == FileItemType.Drive)
                {
                    var driveInfo = new DriveInfo(FullPath);
                    if (!driveInfo.IsReady) //Например если диск поврежден 
                    {
                        Children.Add(new FileItemViewModel(_parentViewModel, "Диск не готов", ""));
                        HasDummyChild = false;
                        _isLoaded = true;
                        return;
                    }
                }

                // Загружаем директории как обычно
                var directories = Directory.GetDirectories(FullPath);
                foreach (var directory in directories)
                {
                    var attributes = File.GetAttributes(directory);
                    if (attributes.HasFlag(FileAttributes.System))
                    {
                        // Пропускаем эту папку
                        continue;
                    }

                    DirectoryInfo dirInfo = new DirectoryInfo(directory);

                    FileItemViewModel directoryItem = new FileItemViewModel(
                        fileExplorerViewModel: _parentViewModel,
                        isExpanded: false,
                        hasDummyChild: true,
                        name: System.IO.Path.GetFileName(directory),
                        size: 0,
                        modifiedDate: dirInfo.LastWriteTime,
                        type: FileItemType.Directory,
                        fullPath: directory
                    );

                    directoryItem.Children.Add(new FileItemViewModel(_parentViewModel, "Loading...", "dummy"));
                    Children.Add(directoryItem);
                }

                HasDummyChild = false;
                _isLoaded = true;
            }
            catch (UnauthorizedAccessException)
            {
                Children.Add(new FileItemViewModel(_parentViewModel, "Нет доступа", ""));
                HasDummyChild = false;
                _isLoaded = true;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Ошибка при загрузке дочерних элементов: {ex.Message}");
                Children.Add(new FileItemViewModel(_parentViewModel, "Ошибка загрузки", ""));
                HasDummyChild = false;
                _isLoaded = true;
            }
        }
        /// <summary>
        /// Загружает дочерние директории и файлы
        /// чтобы затем их отобразить в 
        /// </summary>
        /// <param name="folderPath"></param>
        /// <returns>Возвращает ObservableCollection<FileItemViewModel> в котором дочерние папки и файлы аргумента метода </returns>
        //Метод для ListView
        private async Task<ObservableCollection<FileItemViewModel>> LoadFilesListInCurrentFolderAsync(string folderPath)
        {
            ObservableCollection<FileItemViewModel> list = new();
            await Task.Delay(50); // задержка чтобы не было случайных нажатий по прогрузившемуся
            DirectoryInfo dir = new DirectoryInfo(folderPath);
            try
            {
                foreach (DirectoryInfo subDir in dir.GetDirectories()) // Получаем папки
                {
                    var attributes = File.GetAttributes(subDir.FullName);
                    if (attributes.HasFlag(FileAttributes.System))
                    {
                        // Пропускаем эту папку
                        continue;
                    }
                    FileItemViewModel fileItem = new FileItemViewModel(fileExplorerViewModel: _parentViewModel,
                                                                            isExpanded: false,
                                                                            hasDummyChild: false,// это не для TReeView => нам не нужна эта фигня
                                                                            name: subDir.Name,
                                                                            size: 0,//папка - считать размер всех файлов в папке и суммировать их дело не благодарное. Оссобенно при загрузке 
                                                                            modifiedDate: subDir.LastWriteTime,
                                                                            type: FileItemType.Directory,
                                                                            fullPath: subDir.FullName
                                                                            );
                    list.Add(fileItem);
                }
            }
            catch (UnauthorizedAccessException)
            {
                //добавь логирование
            }
            catch (Exception ex)
            {
                //добавь логирование
            }
            foreach (FileInfo file in dir.GetFiles()) // Получаем файлы
            {
                var attributes = File.GetAttributes(file.FullName);
                if (attributes.HasFlag(FileAttributes.System))
                {
                    // Пропускаем эту папку
                    continue;
                }
                FileItemViewModel fileItem = new FileItemViewModel(fileExplorerViewModel: _parentViewModel,
                                                                        isExpanded: false,
                                                                        hasDummyChild: false,// это не для TReeView => нам не нужна эта фигня
                                                                        name: file.Name,
                                                                        size: file.Length,//папка - считать размер всех файлов в папке и суммировать их дело не благодарное. Оссобенно при загрузке 
                                                                        modifiedDate: file.LastWriteTime,
                                                                        type: FileItemType.File,
                                                                        fullPath: file.FullName
                                                                        );
                list.Add(fileItem);
            }

            return list;
        }
        /// <summary>
        /// Меняет CurrentPath в FileExplorerView
        /// </summary>
        /// <param name="newPath">Новый путь</param>
        private void ChangePathInFileExplorerViewModel(string newPath)
        {
            //WeakReferenceMessenger.Default.Send(new UpdatePathMessage(newPath, _parentViewModel));
            Services.PathMessenger.SendPathChanged(newPath);
        }

        // --------------------
        // Команды для UI
        // --------------------
        /// <summary>
        /// просто метод для теста 
        /// </summary>
        //[RelayCommand]
        //private void MessageBoxRights()
        //{
        //    DirectoryInfo dirInfo = new DirectoryInfo(this.FullPath);
        //    DirectorySecurity dirSecurity = dirInfo.GetAccessControl();

        //    AuthorizationRuleCollection rules = dirSecurity.GetAccessRules(true, true, typeof(System.Security.Principal.NTAccount));

        //    Console.WriteLine("Права на папку:");
        //    foreach (FileSystemAccessRule rule in rules)
        //    {
        //        MessageBox.Show($"Пользователь/Группа: {rule.IdentityReference.Value}");
        //        MessageBox.Show($"Права: {rule.FileSystemRights}");
        //        MessageBox.Show($"Тип доступа: {rule.AccessControlType}");
        //        MessageBox.Show($"Наследуемо: {rule.IsInherited}");
        //        MessageBox.Show("----");
        //    }
        //}





        //[RelayCommand]
        //private void OpenRightsWindow2()
        //{
        //    var vm = new AccessRightsViewModel2(this.FullPath, this.Type);
        //    var window = new FileRightsWindow2()
        //    {
        //        DataContext = vm
        //    };
        //    window.Show();
        //}
        [RelayCommand]
        private void OpenRightsWindow()
        {
            FilePermissionsViewModel vm = new FilePermissionsViewModel(this.FullPath, this.Type);
            var window = new FilePermissionsWindow()
            {
                DataContext = vm
            };
            window.Show();
        }
        //[RelayCommand]
        //private void OpenVulnerabilities()
        //{
        //    var fileAccessRightsViewModel = new AccessRightsViewModel2(this.FullPath, this.Type);
        //    var vulnerabilitiesModel = new VulnerabilitiesViewModel(fileAccessRightsViewModel);
        //    var window = new VulnerabilitiesWindow()
        //    {
        //        DataContext = vulnerabilitiesModel
        //    };
        //    window.Show();
        //}
    }
}
