using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using WinAccessManager.Core.Models;
using WinAccessManager.UI.Services;

namespace WinAccessManager.UI.ViewModels
{
    public partial class FileExplorerViewModel : ObservableObject
    {
        // --------------------
        // Приватные поля
        // --------------------

        // --------------------
        // Observable свойства
        // --------------------

        //Свойства для отображения элементов и путешествия по иерарахии файлов
        [ObservableProperty]
        private ObservableCollection<FileItemViewModel> _filesTreeView = new();
        [ObservableProperty]
        private ObservableCollection<FileItemViewModel> _filesListInCurrentTreeView = new();

        //чтобы хранить текущую папку/диск и отображать ее содержимое 
        [ObservableProperty]
        private FileItemViewModel? _selectedFolder;
        //Путь к текущей папке/диску
        [ObservableProperty]
        private string _currentPath = "";

        // Свойства для выбора элементов и  выбранных элементов

        [ObservableProperty]
        private ObservableCollection<FileItemViewModel> selectedItems = new();

        [ObservableProperty]
        private int selectedItemsCount;


        // --------------------
        // Публичные свойства
        // --------------------

        // Свойство для определения типа контекстного меню.
        // Т.к они вычисляемые - значение они хранят. Значения вычисляются при обращение к свойствам
        public bool IsMultipleSelection => SelectedItemsCount > 1;
        public bool IsSingleSelection => SelectedItemsCount == 1;

        // --------------------
        // Конструкторы
        // --------------------

        public FileExplorerViewModel()
        {
            //WeakReferenceMessenger.Default.Register<UpdatePathMessage>(this, (_, message) =>
            //{
            //    if(message.TargetViewModel == this)
            //    {
            //        this.CurrentPath = message.NewPath;
            //    }
            //});
            //Подписываемся на событие из Service.PathMessenger 
            PathMessenger.PathChanged += OnPathChanged;

            // Это метод-обработчик, который будет вызван при срабатывании события
            // PathMessenger.PathChanged += (newPath) => { this.CurrentPath = newPath; };
            // Можно использовать и лямбда-выражение, но так понятнее
            LoadDrives();
        }

        // --------------------
        // Методы для работы с selectedItems
        // --------------------
        // Обрабатывает переприсваивание selectedItems
        partial void OnSelectedItemsChanged(ObservableCollection<FileItemViewModel> value)
        {
            SelectedItemsCount = value?.Count ?? 0;
            //OnPropertyChanged сообщает WPF (или любому UI, который использует data binding), что  у свойства поменилось значение,
            //надо обновить интерфейс
            OnPropertyChanged(nameof(IsMultipleSelection)); 
            OnPropertyChanged(nameof(IsSingleSelection));
        }

        // Метод для добавления элемента в selectedItems
        public void AddToSelection(FileItemViewModel item)
        {
            if (!SelectedItems.Contains(item))
            {
                SelectedItems.Add(item);
                SelectedItemsCount = SelectedItems.Count;
                OnPropertyChanged(nameof(IsMultipleSelection));
                OnPropertyChanged(nameof(IsSingleSelection));
            }
        }

        // Метод для удаления элемента из selectedItems
        public void RemoveFromSelection(FileItemViewModel item)
        {
            if (SelectedItems.Contains(item))
            {
                SelectedItems.Remove(item);
                SelectedItemsCount = SelectedItems.Count;
                OnPropertyChanged(nameof(IsMultipleSelection));
                OnPropertyChanged(nameof(IsSingleSelection));
            }
        }

        // Метод для очистки всех выбранных элементов
        public void ClearSelectionMethod()
        {
            var itemsToUncheck = SelectedItems.ToList(); // Создаем копию (в ней ссылки на FileItemViewModel'ы)
            foreach (var item in itemsToUncheck)
            {
                // Снимаем галочки у FileItemViewModel'ов. Если этого не сделать в UI FileItemViewModel'ы будут выделены
                item.IsChecked = false; 
            }
            SelectedItems.Clear();
            SelectedItemsCount = 0;
            OnPropertyChanged(nameof(IsMultipleSelection));
            OnPropertyChanged(nameof(IsSingleSelection));
        }




        // --------------------
        // Методы для работы с UI 
        // --------------------

        //метод для обновления пути при выборе нового FileItemViewModel для UI  
        private void OnPathChanged(string newPath)
        {
            this.CurrentPath = newPath;
        }
        partial void OnSelectedFolderChanged(FileItemViewModel? value)
        {
            if (value != null)
            {
                _ = FindAndSelectByPath(value.FullPath);
            }
        }
        //public FileItemViewModel? SelectedListItem
        //{
        //    get => _selectedListItem;
        //    set
        //    {
        //        _selectedListItem = value;
        //        OnPropertyChanged(nameof(SelectedListItem)); // если ты используешь ObservableObject
        //        if (_selectedListItem != null)
        //        {
        //            _ = FindAndSelectByPath(_selectedListItem.FullPath); // просто вызываем метод
        //        }
        //    }
        //}

       

        // --------------------
        // Методы для загрузки файлов и папок
        // --------------------
        private void LoadDrives()
        {
            // Создаем корневой элемент "Мой компьютер"
            var computerItem = new FileItemViewModel(
                fileExplorerViewModel: this,
                name: "Мой компьютер",
                fullPath: "", // Пустой путь для корневого элемента
                type: FileItemType.Computer,
                isExpanded: true, // Можно сразу раскрыть
                hasDummyChild: false, // У нас уже есть дети (диски)
                size: 0,
                modifiedDate: DateTime.MinValue
            );

            // Добавляем все доступные диски как дочерние элементы
            foreach (var drive in DriveInfo.GetDrives())
            {
                var driveItem = new FileItemViewModel(
                    fileExplorerViewModel: this,
                    name: $"{drive.Name} ", // Можно добавить тип диска для красоты
                    fullPath: drive.RootDirectory.FullName,
                    type: FileItemType.Drive,
                    isExpanded: false,
                    hasDummyChild: true,
                    size: drive.IsReady ? drive.TotalSize : 0, // Показываем размер если диск готов
                    modifiedDate: DateTime.MinValue
                );

                // Добавляем заглушку для возможности раскрытия
                driveItem.Children.Add(new FileItemViewModel(this, "Loading...", "dummy"));

                // Добавляем диск как дочерний элемент компьютера
                computerItem.Children.Add(driveItem);

                //Добавляем диск в список справа в UI
                FilesListInCurrentTreeView.Add(driveItem);
            }

            // Добавляем корневой элемент в дерево
            FilesTreeView.Add(computerItem);
        }

        //нету проверки на неход
        public async Task FindAndSelectByPath(string path)
        {

            // Очищаем и перезагружаем дерево
            FilesTreeView.Clear();
            LoadDrives();

            // Если путь пустой, выбираем корневой элемент
            if (string.IsNullOrWhiteSpace(path))
            {
                var computerItem = FilesTreeView.FirstOrDefault(f => f.Type == FileItemType.Computer);
                if (computerItem != null)
                {
                    computerItem.IsSelected = true;
                    computerItem.IsExpanded = true;
                }
                return;
            }

            path = path.TrimEnd('\\'); 
            string[] pathParts = //path.Split(new[] { "\\" }, StringSplitOptions.RemoveEmptyEntries);
                path.Split(
                new[] { Path.DirectorySeparatorChar },
                StringSplitOptions.RemoveEmptyEntries
                );
            // Если первый элемент — диск, убедимся, что он оканчивается '\'
            if (pathParts.Length > 0 && pathParts[0].Length == 2 && pathParts[0][1] == ':')
            {
                pathParts[0] += Path.DirectorySeparatorChar; // "C:" -> "C:\"
            }
            FileItemViewModel? current = null;

            // Начинаем с корневого элемента "Мой компьютер"
            //! работает только при соблюдении регистра. надо исправить
            var computerRoot = FilesTreeView.FirstOrDefault(f => f.Type == FileItemType.Computer); 
            if (computerRoot == null) return;

            computerRoot.IsExpanded = true;

            IEnumerable<FileItemViewModel> currentLevel = computerRoot.Children; // Ищем среди дисков

            string growingPath = "";

            for (int i = 0; i < pathParts.Length; i++)
            {
                // Собираем путь по кусочкам
                growingPath = Path.Combine(pathParts.Take(i + 1).ToArray());

                current = currentLevel.FirstOrDefault(f => f.FullPath.Equals(growingPath, StringComparison.OrdinalIgnoreCase));

                if (current == null)
                {
                    // Не нашли — путь битый или дерево не загружено
                    return;
                }

                // Загружаем детей текущего узла
                await current.LoadChildrenAsync();
                if (i < pathParts.Length - 1) current.IsExpanded = true;

                // Переходим на следующий уровень
                currentLevel = current.Children;
            }

            // Выделяем найденный элемент
            if (current != null && current.FullPath.Equals(growingPath, StringComparison.OrdinalIgnoreCase))
            {
                current.IsSelected = true;
            }
        }
        // --------------------
        // Команды для UI
        // --------------------


        [RelayCommand]
        private async Task FindAndSelectByPathAsync()
        {
            //if (string.IsNullOrWhiteSpace(CurrentPath))
            //    return;

            //логика поиска и выделения по пути
            await FindAndSelectByPath(CurrentPath);
            await Task.Delay(100); // временная заглушка
        }




        //команда для массвого анализа выбранных файлов
        //[RelayCommand]
        //private void OpenMultiFileVulnerabilitiesWindow()
        //{
        //    // Проверяем, что есть выбранные элементы
        //    if (SelectedItems == null || SelectedItems.Count == 0)
        //    {
        //        //delete
        //        //System.Windows.MessageBox.Show("Не выбрано ни одного элемента для анализа.");
        //        return;
        //    }

        //    // Создаем список путей выбранных файлов/папок
        //    var selectedPaths = SelectedItems.Select(item => new KeyValuePair<string, FileItemType>(item.FullPath, item.Type)).ToList();

        //    // Создаем ViewModel для окна уязвимостей с множественными файлами
        //    // Здесь нужно будет создать конструктор, принимающий список путей
        //    var vulnerabilitiesViewModel = new MultiFileVulnerabilitiesViewModel(selectedPaths);

        //    var window = new MultiFileVulnerabilitiesWindow()
        //    {
        //        DataContext = vulnerabilitiesViewModel
        //    };

        //    window.Show();
        //}
        // Команда для очистки выбора
        [RelayCommand]
        private void ClearSelection()
        {
            ClearSelectionMethod();
        }

        // Команда для выбора всех элементов
        [RelayCommand]
        private void SelectAll()
        {
            foreach (var item in FilesListInCurrentTreeView)
            {
                item.IsChecked = true;
            }
        }

        // Команда для инвертирования выбора
        [RelayCommand]
        private void InvertSelection()
        {
            foreach (var item in FilesListInCurrentTreeView)
            {
                item.IsChecked = !item.IsChecked;
            }
        }
    }
}
