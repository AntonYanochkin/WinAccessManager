using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace WinAccessManager.UI.Helpers
{
    public static class GridViewColumnSizer
    {
        public static readonly DependencyProperty AutoSizeColumnsProperty =
            DependencyProperty.RegisterAttached("AutoSizeColumns", typeof(bool), typeof(GridViewColumnSizer),
                new PropertyMetadata(false, OnAutoSizeColumnsChanged));

        public static bool GetAutoSizeColumns(DependencyObject obj)
        {
            return (bool)obj.GetValue(AutoSizeColumnsProperty);
        }

        public static void SetAutoSizeColumns(DependencyObject obj, bool value)
        {
            obj.SetValue(AutoSizeColumnsProperty, value);
        }

        private static void OnAutoSizeColumnsChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is ListView listView && (bool)e.NewValue)
            {
                listView.Loaded += OnListViewLoaded;
            }
            else if (d is ListView oldListView && (bool)e.OldValue)
            {
                oldListView.Loaded -= OnListViewLoaded;
            }
        }

        private static void OnListViewLoaded(object sender, RoutedEventArgs e)
        {
            if (sender is ListView listView)
            {
                if (listView.View is GridView gridView)
                {
                    listView.SizeChanged += (s, args) => ResizeColumns(listView, gridView);
                    ResizeColumns(listView, gridView);
                }
            }
        }

        private static async void ResizeColumns(ListView listView, GridView gridView)
        {
            // Ждём следующего цикла рендеринга
            await Task.Delay(10);
            double totalFixed = gridView.Columns.Where(c => c.Width > 0).Sum(c => c.Width);
            double remainingWidth = listView.ActualWidth - totalFixed - 20; // 20 is a small margin for the scrollbar

            var autoSizedColumns = gridView.Columns.Where(c => c.Width == 0).ToList();
            if (autoSizedColumns.Any())
            {
                double columnWidth = remainingWidth / autoSizedColumns.Count;
                foreach (var column in autoSizedColumns)
                {
                    column.Width = columnWidth > 0 ? columnWidth : 0.1; // Ensure width is not zero
                }
            }
        }
    }
}
