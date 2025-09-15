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
//using Pin2.Models;
//using Pin2.Services;
//using Pin2.Views;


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
        public FileItemViewModel(FileExplorerViewModel fileExplorerViewModel, bool isExpanded, bool hasDummyChild, string name, long size, DateTime modifiedDate, FileItemType type, string fullPath)
        {
            _parentViewModel = fileExplorerViewModel;
            IsExpanded = isExpanded;
            HasDummyChild = hasDummyChild;
            Name = name;
            Size = size;
            ModifiedDate = modifiedDate;
            Type = type;
            FullPath = fullPath;
            //(OwnerName, OwnerSid) = PermissionService.GetOwner(fullPath);
            IsChecked = false; 

            Icon = Helpers.IconExtractor.GetSmallIcon(fullPath);
        }
        //Этот констурктор для TreeView(чтобы не грузить то, что не надо)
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
        // Метод для обработки изменения чекбокса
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

        partial void OnIsSelectedChanging(bool value)
        {
            if (value)
            {
                // Для корневого элемента "Мой компьютер" показываем список дисков
                if (this.Type == FileItemType.Computer)
                {
                    LoadDrivesListAsync(); // Загружаем диски в ListView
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

        private async void LoadFilesListAsync(string path)
        {
            var files = await LoadFilesListInCurrentFolderAsync(path);
            _parentViewModel.FilesListInCurrentTreeView = files;
        }
        

        // Метод для загрузки дисков в ListView
        private async void LoadDrivesListAsync()
        {
            var drivesList = await LoadDrivesInCurrentFolderAsync();
            _parentViewModel.FilesListInCurrentTreeView = drivesList;
        }

        // FileItemViewModel с Fullpath="Мой компьютер" не существует в ОС - пришлось сделать этот метод чтобы при нажатии на FileItemViewModel Мой компьютер" в ListView выводиилсь диски
        private async Task<ObservableCollection<FileItemViewModel>> LoadDrivesInCurrentFolderAsync()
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
                    name: $"{drive.Name} ({drive.DriveType})",
                    size: drive.IsReady ? drive.TotalSize : 0,
                    modifiedDate: DateTime.MinValue,
                    type: FileItemType.Drive,
                    fullPath: drive.RootDirectory.FullName
                );

                list.Add(driveItem);
            }

            return list;
        }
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
                // Проверяем, что это не Computer тип
                if (Type == FileItemType.Computer) return;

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
                
            }
            catch (Exception ex)
            {
                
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
        [RelayCommand]
        private void MessageBoxRights()
        {
            DirectoryInfo dirInfo = new DirectoryInfo(this.FullPath);
            DirectorySecurity dirSecurity = dirInfo.GetAccessControl();

            AuthorizationRuleCollection rules = dirSecurity.GetAccessRules(true, true, typeof(System.Security.Principal.NTAccount));

            Console.WriteLine("Права на папку:");
            foreach (FileSystemAccessRule rule in rules)
            {
                MessageBox.Show($"Пользователь/Группа: {rule.IdentityReference.Value}");
                MessageBox.Show($"Права: {rule.FileSystemRights}");
                MessageBox.Show($"Тип доступа: {rule.AccessControlType}");
                MessageBox.Show($"Наследуемо: {rule.IsInherited}");
                MessageBox.Show("----");
            }
        }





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
