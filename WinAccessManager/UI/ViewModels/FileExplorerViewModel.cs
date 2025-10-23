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
using System.Windows;
using WinAccessManager.Core.Models;
using WinAccessManager.UI.Services;
using WinAccessManager.UI.Views;
using WinAccessManager.UI.Views.FixVulnerabilitiesViews;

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
        private ObservableCollection<FileItemViewModel> _selectedItems = new();

        [ObservableProperty]
        private int _selectedItemsCount;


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
        /// <summary>
        /// Инициализирует FileExplorerViewModel, подписывается на изменения пути и загружает список дисков 
        /// </summary>
        public FileExplorerViewModel()
        {
            //Подписываемся на событие из Service.PathMessenger 
            PathMessenger.PathChanged += OnPathChanged;
            // Это метод-обработчик, который будет вызван при срабатывании события
            // PathMessenger.PathChanged += (newPath) => { this.CurrentPath = newPath; };
            // Можно использовать и лямбда-выражение, но мне кажется так понятнее
            LoadDrives();
        }

        // --------------------
        // Методы для работы с selectedItems
        // --------------------
        /// <summary>
        /// Вызывается при изменении коллекции SelectedItems. 
        /// Обновляет счетчик выбранных элементов и уведомляет UI об изменении зависимых свойств.
        /// </summary>
        /// <param name="value">Коллекция выбранных в UI элементов</param>
        // Обрабатывает переприсваивание selectedItems
        partial void OnSelectedItemsChanged(ObservableCollection<FileItemViewModel> value)
        {
            SelectedItemsCount = value?.Count ?? 0;
            //OnPropertyChanged сообщает WPF (или любому UI, который использует data binding), что  у свойства поменилось значение,
            //и надо обновить интерфейс
            OnPropertyChanged(nameof(IsMultipleSelection)); 
            OnPropertyChanged(nameof(IsSingleSelection));
        }
        /// <summary>
        /// Добавляет новый FileItemViewModel в SelectedItems.
        /// Срабатывает когда у FileItemViewModel'а IsChecked становится true.
        /// Обновляет счетчик выбранных элементов и уведомляет UI об изменении зависимых свойств.
        /// </summary>
        /// <param name="item"></param>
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
        /// <summary>
        /// Удаляет конкретный FileItemViewModel из SelectedItems.
        /// Срабатывает когда у FileItemViewModel'а IsChecked становится из true в false.
        /// Обновляет счетчик выбранных элементов и уведомляет UI об изменении зависимых свойств.
        /// </summary>
        /// <param name="item"></param>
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
        /// <summary>
        /// Очищает SelectedItems.
        /// Обновляет счетчик выбранных элементов и уведомляет UI об изменении зависимых свойств.
        /// </summary>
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
        /// <summary>
        /// Обновляет <see cref="CurrentPath"/> на FullPath того FileItem'а по которому кликнули.
        /// сервис <c>PathMessenger</c> отправляет событие изменения пути.
        /// </summary>
        /// <param name="newPath">Новый путь к выбранной папке или диску.</param>
        //метод для обновления пути при выборе нового FileItemViewModel для UI  
        private void OnPathChanged(string newPath)
        {
            this.CurrentPath = newPath;
        }
        /// <summary>
        /// Вызывается при изменении <see cref="SelectedFolder"/>. 
        /// Если аргумент не null - вызывает метод <see cref="FindAndSelectByPath"/>.
        /// </summary>
        /// <param name="value"></param>
        partial void OnSelectedFolderChanged(FileItemViewModel? value)
        {
            if (value != null)
            {
                _ = FindAndSelectByPath(value.FullPath);
            }
        }



        // --------------------
        // Методы для загрузки файлов и папок
        // --------------------
        /// <summary>
        /// Создает корневой элемент "Мой компьютер" и загружает доступные диски.
        /// Добавляет "Мой компьютер" в <see cref="FilesTreeView"/>.
        /// Добавляет "Мой компьютер" в <see cref="FilesListInCurrentTreeView"/>.
        /// </summary>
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

        /// <summary>
        /// Ищет элемент путь к которому равен аргументу метода.
        /// В процессе раскрывает TreeView и нажимает на искомый элемент загружая его детей в 
        /// <see cref="FilesListInCurrentTreeView"/> и <see cref="FilesTreeView"/>
        /// </summary>
        /// <param name="path">Путь по которому надо найти папку/диск</param>
        /// <returns></returns>
        //нету проверки на неход
        public async Task FindAndSelectByPath(string path)
        {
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

                // Если узел хранит заглушку - загружаем детей текущего узла
                if (current.HasDummyChild && current.Children.Count == 1) await current.LoadChildrenAsync();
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

        /// <summary>
        /// Выполняет поиск элемента по указанному пути
        /// </summary>
        /// <returns></returns>
        [RelayCommand]
        private async Task FindAndSelectByPathAsync()
        {
            //логика поиска и выделения по пути
            await FindAndSelectByPath(CurrentPath);
        }



        /// <summary>
        /// Очищает <see cref="SelectedItems"/>
        /// </summary>
        [RelayCommand]
        private void ClearSelection()
        {
            ClearSelectionMethod();
        }

        /// <summary>
        /// Выбирает (Добавляет в <see cref="SelectedItems"/>) все элементы из <see cref="FilesListInCurrentTreeView"/>
        /// </summary>
        // Команда для выбора всех элементов
        [RelayCommand]
        private void SelectAll()
        {
            foreach (var item in FilesListInCurrentTreeView)
            {
                item.IsChecked = true;
            }
        }
        /// <summary>
        /// Инвертирует выбор элементов из <see cref="FilesListInCurrentTreeView"/>
        /// </summary>
        // Команда для инвертирования выбора
        [RelayCommand]
        private void InvertSelection()
        {
            foreach (var item in FilesListInCurrentTreeView)
            {
                item.IsChecked = !item.IsChecked;
            }
        }

        //команда для массвого анализа выбранных файлов

        [RelayCommand]
        private void OpenMultiFileVulnerabilitiesWindow()
        {
            // Проверяем, что есть выбранные элементы
            if (SelectedItems == null || SelectedItems.Count == 0)
            {
                //так нельзя(нарушаю MVVM), но пока так
                MessageBox.Show("Не выбрано ни одного элемента для анализа.");
                return;
            }

            // Создаем список путей выбранных файлов/папок
            var selectedPaths = SelectedItems.Select(item => new KeyValuePair<string, FileItemType>(item.FullPath, item.Type)).ToList();

            // Создаем ViewModel для окна уязвимостей с множественными файлами
            // Здесь нужно будет создать конструктор, принимающий список путей
            var vulnerabilitiesViewModel = new MultiFileVulnerabilitiesViewModel(selectedPaths);

            var window = new MultiFileVulnerabilitiesWindow()
            {
                DataContext = vulnerabilitiesViewModel
            };

            window.Show();
        }
    }
}
