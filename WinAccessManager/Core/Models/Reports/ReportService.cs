using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection.Metadata;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using WinAccessManager.Core.Services;

namespace WinAccessManager.Core.Models.Reports
{
    class ReportService
    {
        /// <summary>
        /// Генерирует по результатам анализа(параметр reports) текстовый отчет об уязвимостях доступа к файлам
        /// </summary>
        /// <param name="reports">Список отчетов(каждый элемент описывает резулььат анализа для 1 файла)</param>
        /// <param name="outputPath">Путь для сохранения итогового файла</param>
        public static void GenerateTextReport(List<FileVulnerabilityReport> reports,  string outputPath)
        {

            var sb = new StringBuilder();

            foreach (FileVulnerabilityReport report in reports)
            {
                sb.AppendLine($"Файл: {report.FilePath}");
                if (!string.IsNullOrEmpty(report.Error))
                {
                    sb.AppendLine($"Ошибка: {report.Error}");
                    sb.AppendLine();
                    continue;
                }

                foreach (VulnerabilityCheck check in report.Checks)
                {
                    //получаю инфу о сидах и правах
                    List<RuleInfo> ruleInfoCurrentChecks = VulnerabilitiesHelper.GetRuleInfos(check.VulnerableFileSystemAccessRules);
                    sb.AppendLine($"- Описание: {check.Description}");
                    //sb.AppendLine($"  Серьезность: {check.Severity}");
                    sb.AppendLine($"  Рекомендация: {check.Recommendation}");

                    foreach (RuleInfo ruleInfoCurrentCheck in ruleInfoCurrentChecks)
                    {
                        sb.AppendLine("  Задействованое Имя/SID:");
                        sb.AppendLine($"    - {ruleInfoCurrentCheck.AccountName}/{ruleInfoCurrentCheck.Sid}");
                        sb.AppendLine("  Права:");
                        sb.AppendLine($"    - {ruleInfoCurrentCheck.Rights}");
                    }

                        sb.AppendLine($"  Исправлено: {(check.IsFixed ? "Да" : "Нет")}");
                    sb.AppendLine();
                }
            }

            File.WriteAllText(outputPath, sb.ToString(), Encoding.UTF8);
        }
        /// <summary>
        /// Генерирует по результатам анализа(параметр reports) csv отчет об уязвимостях доступа к файлам
        /// </summary>
        /// <param name="reports">Список отчетов(каждый элемент описывает резулььат анализа для 1 файла)</param>
        /// <param name="outputPath">Путь для сохранения итогового файла</param>
        public static void GenerateCsvReport(List<FileVulnerabilityReport> reports, string outputPath)
        {
            var sb = new StringBuilder();

            // Заголовки
            //sb.AppendLine("Файл;Описание;Серьезность;Рекомендация;Задействованные SID;Права;Исправлено");
            sb.AppendLine("Файл;Описание;Рекомендация;Задействованные Имена;Задействованные SID;Права;Исправлено");
            foreach (FileVulnerabilityReport report in reports)
            {
                if (!string.IsNullOrEmpty(report.Error))
                {
                    sb.AppendLine($"{Escape(report.FilePath)};ОШИБКА: {Escape(report.Error)};;;;;");
                    continue;
                }

                foreach (VulnerabilityCheck check in report.Checks)
                {
                    //получаю инфу о сидах и правах
                    List<RuleInfo> ruleInfoCurrentChecks = VulnerabilitiesHelper.GetRuleInfos(check.VulnerableFileSystemAccessRules);

                    foreach (RuleInfo ruleInfoCurrentCheck in ruleInfoCurrentChecks)
                    {
                        sb.AppendLine($"{Escape(report.FilePath)};" +
                                  $"{Escape(check.Description)};" +
                                  //$"{check.Severity};" +
                                  $"{Escape(check.Recommendation)};" +
                                  $"{Escape(ruleInfoCurrentCheck.AccountName!)};" +
                                  $"{Escape(ruleInfoCurrentCheck.Sid!)};" +
                                  $"{Escape(ruleInfoCurrentCheck.Rights!)};" +
                                  $"{(check.IsFixed ? "Да" : "Нет")}");
                    }                   
                }
            }

            File.WriteAllText(outputPath, sb.ToString(), Encoding.UTF8);
        }
        /// <summary>
        /// Генерирует PDF-отчёт об уязвимостях доступа к файлам.
        /// В отчёте перечисляются проверенные файлы, обнаруженные уязвимости,
        /// рекомендации по их устранению и статус исправления. 
        /// </summary>
        /// <param name="reports">Список отчетов(каждый элемент описывает резулььат анализа для 1 файла)</param>
        /// <param name="outputPath">Путь для сохранения итогового файла</param>
        public static void GeneratePdfReport(List<FileVulnerabilityReport> reports, string outputPath)
        {
            QuestPDF.Settings.License = LicenseType.Community;

            QuestPDF.Fluent.Document.Create(container =>
            {
                container.Page(page =>
                {
                    page.Size(PageSizes.A4);
                    page.Margin(30);
                    page.DefaultTextStyle(x => x.FontSize(12));

                    page.Header().Text("Отчет об уязвимостях доступа к файлам")
                        .SemiBold().FontSize(18)
                        .FontColor(QuestPDF.Helpers.Colors.Blue.Medium)
                        .AlignCenter();

                    page.Content().Column(column =>
                    {
                        foreach (FileVulnerabilityReport report in reports)
                        {
                            column.Item().Element(section =>
                            {
                                section.PaddingBottom(15)
                                       .BorderBottom(1)
                                       .BorderColor(QuestPDF.Helpers.Colors.Grey.Lighten2)
                                       .Column(inner =>
                                       {
                                           inner.Item().Text($"📄 Файл: {report.FilePath}")
                                                .SemiBold().FontSize(14).FontColor(QuestPDF.Helpers.Colors.Black);

                                           if (!string.IsNullOrEmpty(report.Error))
                                           {
                                               inner.Item().Text($"❌ Ошибка анализа: {report.Error}")
                                                    .FontColor(QuestPDF.Helpers.Colors.Red.Darken2).Italic();
                                           }
                                           else
                                           {
                                               foreach (VulnerabilityCheck check in report.Checks)
                                               {
                                                   //получаю инфу о сидах и правах
                                                   List<RuleInfo> ruleInfoCurrentCheck = VulnerabilitiesHelper.GetRuleInfos(check.VulnerableFileSystemAccessRules);
                                                   //var colors = GetColorsForSeverity(check.Severity);
                                                   var colors = GetColorsForSeverity(VulnerabilitySeverity.Hard);
                                                   inner.Item().Element(vulContainer =>
                                                   {
                                                       vulContainer.Border(1)
                                                                   .BorderColor(colors.borderColor)
                                                                   .Background(colors.bgColor)
                                                                   .Padding(10)
                                                                   .Column(vul =>
                                                                   {
                                                                       vul.Item().Text($"🔎 Описание: {check.Description}").SemiBold();
                                                                       vul.Item().Text($"🛠 Рекомендация: {check.Recommendation}");

                                                                       if (ruleInfoCurrentCheck?.Count > 0)
                                                                       {
                                                                           vul.Item().Text("👤 Задействованные SID и права доступа:");
                                                                           foreach (var rule in ruleInfoCurrentCheck)
                                                                           {
                                                                               string sidInfo = string.IsNullOrEmpty(rule.AccountName)
                                                                                   ? rule.Sid ?? "<неизвестный SID>"
                                                                                   : $"{rule.AccountName} ({rule.Sid})";

                                                                               string rightsInfo = string.IsNullOrEmpty(rule.Rights)
                                                                                   ? "<неизвестные права>"
                                                                                   : rule.Rights;

                                                                               vul.Item().Text($"• {sidInfo} — {rightsInfo}").Italic();
                                                                           }
                                                                       }

                                                                       vul.Item().Text($"✅ Исправлено: {(check.IsFixed ? "Да" : "Нет")}")
                                                                                 .FontColor(check.IsFixed ? QuestPDF.Helpers.Colors.Green.Darken2 : QuestPDF.Helpers.Colors.Red.Darken2);
                                                                   });
                                                   });
                                               }
                                           }
                                       });
                            });
                        }
                    });

                    page.Footer().AlignRight().Text(text =>
                    {
                        text.Span("Страница ");
                        text.CurrentPageNumber();
                        text.Span(" из ");
                        text.TotalPages();
                    });
                });
            }).GeneratePdf(outputPath);
        }
        /// <summary>
        /// Возвращает набор цветов (фон и рамка) для визуального отображения
        /// уровня серьёзности уязвимости в отчётах.
        /// Используется при генерации PDF отчёта. 
        /// </summary>
        /// <param name="severity">Уровень серьёзности уязвимости</param>
        /// <returns>Кортеж, содержащий:
        /// <list type="bullet">
        /// <item><description><c>bgColor</c> — цвет фона (в формате HEX).</description></item>
        /// <item><description><c>borderColor</c> — цвет рамки (в формате HEX).</description></item>
        /// </list></returns>
        private static (string bgColor, string borderColor) GetColorsForSeverity(VulnerabilitySeverity severity)
        {
            return severity switch
            {
                VulnerabilitySeverity.Light => ("#d4edda", "#155724"),   // Зеленый
                VulnerabilitySeverity.Medium => ("#fff3cd", "#856404"), // Желтый
                VulnerabilitySeverity.Hard => ("#f8d7da", "#721c24"),    // Красный
                _ => (QuestPDF.Helpers.Colors.Grey.Lighten3, QuestPDF.Helpers.Colors.Grey.Darken2)
            };
        }
        /// <summary>
        /// Возвращает цветовую метку для уровня серьёзности уязвимости.
        /// Используется при визуализации отчётов (PDF, UI и т.д.)
        /// </summary>
        /// <param name="severity">Уровень серьёзности уязвимости</param>
        /// <returns>
        /// Строка с цветом из <see cref="QuestPDF.Helpers.Colors"/>,
        /// соответствующая указанному уровню серьёзности
        /// </returns>
        private static string GetSeverityColor(VulnerabilitySeverity severity)
        {
            return severity switch
            {
                VulnerabilitySeverity.Light => QuestPDF.Helpers.Colors.Green.Darken2,
                VulnerabilitySeverity.Medium => QuestPDF.Helpers.Colors.Orange.Darken2,
                VulnerabilitySeverity.Hard => QuestPDF.Helpers.Colors.Red.Medium,
                _ => QuestPDF.Helpers.Colors.Grey.Darken1
            };
        }

        /// <summary>
        /// Безопасно очищает строку для вывода в отчёты и логи.
        /// Вспомогательный метод для <see cref="GenerateCsvReport"/>.
        /// Убирает разделители, переносы строк и избыточные пробелы
        /// </summary>
        /// <param name="input">строка которую нужно очистить от "опасных символов"</param>
        /// <returns></returns>
        private static string Escape(string input)
        {
            // Убираем возможные точки с запятыми и переводим строки в одинарный формат
            return input?.Replace(";", ",").Replace("\r", "").Replace("\n", " ") ?? "";
        }
    }
}
