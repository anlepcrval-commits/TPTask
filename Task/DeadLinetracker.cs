using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.Data.SqlClient;

namespace Task
{
    public class DeadLinetracker
    {
        private const string ConnectionString =
            "Server=DESKTOP-K58I3L1;Database=DeadLine;Trusted_Connection=True;TrustServerCertificate=True;";

        private const string TableName = "DeadLineItem";

        public class DlItem
        {
            public int DLId { get; set; }
            public string DLTitle { get; set; } = string.Empty;
            public DateTime DLDate { get; set; }
            public bool DLFlag { get; set; }

            public override string ToString()
            {
                string status = DLFlag ? "[x]" : "[ ]";
                return $"#{DLId} {status} {DLTitle} — до {DLDate:dd.MM.yyyy}";
            }
        }

        private List<DlItem> LoadAllFromDb()
        {
            List<DlItem> items = new List<DlItem>();

            using var connection = new SqlConnection(ConnectionString);
            connection.Open();

            string sql = $"SELECT DLId, DLTitle, DLDate, DLFlag FROM {TableName} ORDER BY DLDate ASC, DLId ASC";
            using var command = new SqlCommand(sql, connection);
            using var reader = command.ExecuteReader();

            while (reader.Read())
            {
                items.Add(new DlItem
                {
                    DLId = reader.GetInt32(0),
                    DLTitle = reader.GetString(1),
                    DLDate = reader.GetDateTime(2),
                    DLFlag = reader.GetBoolean(3)
                });
            }

            return items;
        }

        public void ShowSoon(int soonDays = 3)
        {
            var all = LoadAllFromDb();
            DateTime today = DateTime.Today;
            DateTime soonLimit = today.AddDays(soonDays);

            int total = all.Count;
            int completed = all.Count(x => x.DLFlag);
            int active = total - completed;
            int overdue = all.Count(x => !x.DLFlag && x.DLDate.Date < today);
            int dueToday = all.Count(x => !x.DLFlag && x.DLDate.Date == today);
            int dueSoon = all.Count(x => !x.DLFlag && x.DLDate.Date > today && x.DLDate.Date <= soonLimit);

            var urgent = all
                .Where(x => !x.DLFlag && x.DLDate.Date <= soonLimit)
                .OrderBy(x => x.DLDate)
                .ThenBy(x => x.DLId)
                .ToList();
            Console.Clear();
            Console.WriteLine();
            Console.WriteLine("================ СРОЧНЫЕ ДЕДЛАЙНЫ ===============");
            Console.WriteLine($" Всего: {total,-3} │ В работе: {active,-3} │ Выполнено: {completed,-3} ");
            Console.WriteLine($"║Просрочено: {overdue,-2} │ Сегодня: {dueToday,-2} │ Ближайшие {soonDays} дн.: {dueSoon,-2} ");
            Console.WriteLine("=================================================");

            if (urgent.Count == 0)
            {
                Console.WriteLine("Срочных или просроченных задач нет.");
                return;
            }

            foreach (var item in urgent)
            {
                int daysLeft = (item.DLDate.Date - today).Days;
                string tag = daysLeft < 0
                    ? $"просрочено на {-daysLeft} дн."
                    : daysLeft == 0
                        ? "сегодня!"
                        : $"через {daysLeft} дн.";

                Console.WriteLine($"  • #{item.DLId} {item.DLTitle} ({item.DLDate:dd.MM.yyyy}) — {tag}");
            }
        }

        
        public void ShowAll()
        {
            var all = LoadAllFromDb();

            Console.WriteLine("\n=== ВСЕ ДЕДЛАЙНЫ ===");
            if (all.Count == 0)
            {
                Console.WriteLine("Список дедлайнов пуст.");
                return;
            }

            foreach (var item in all)
            {
                Console.WriteLine(item);
            }
        }

        public void Run(int soonDays = 3)
        {
            
            

            try
            {
                ShowSoon(soonDays);
            }
            catch (SqlException ex)
            {
                Console.WriteLine($"\nОшибка подключения/чтения БД: {ex.Message}");
            }

            while (true)
            {
                Console.WriteLine();
                Console.WriteLine("[s] Только срочные | [A] Показать все | [+] Добавить | [T] Статус по ID | [D] Удалить по ID | [0] Выход");
                Console.Write("Команда: ");

                string? cmd = Console.ReadLine()?.Trim().ToLowerInvariant();

                try
                {
                    switch (cmd)
                    {
                        case "s":
                            ShowSoon(soonDays);
                            break;
                        case "a":
                            ShowAll();
                            break;
                        case "+":
                            AddFromConsole();
                            ShowSoon(soonDays);
                            break;
                        case "t":
                            ToggleFromConsole();
                            ShowSoon(soonDays);
                            break;
                        case "d":
                            DeleteFromConsole();
                            ShowSoon(soonDays);
                            break;
                        case "0":
                            return;
                        default:
                            Console.WriteLine("Неизвестная команда.");
                            break;
                    }
                }
                catch (SqlException ex)
                {
                    Console.WriteLine($"Ошибка SQL Server: {ex.Message}");
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Ошибка: {ex.Message}");
                }
            }
        }

        private void AddFromConsole()
        {
            Console.Write("Название: ");
            string? title = Console.ReadLine()?.Trim();
            if (string.IsNullOrWhiteSpace(title))
            {
                Console.WriteLine("Название не может быть пустым.");
                return;
            }

            Console.Write("Дата (например, 2026-12-15 или 15.12.2026): ");
            string? dateInput = Console.ReadLine()?.Trim();
            if (!DateTime.TryParse(dateInput, CultureInfo.CurrentCulture, DateTimeStyles.None, out DateTime parsedDate))
            {
                Console.WriteLine("Некорректный формат даты.");
                return;
            }

            Console.Write("Уже выполнено? (y/n): ");
            string? doneInput = Console.ReadLine()?.Trim().ToLowerInvariant();
            bool isDone = doneInput is "y" or "yes" or "д" or "да" or "1";

            using var connection = new SqlConnection(ConnectionString);
            connection.Open();

            string sql = $"INSERT INTO {TableName} (DLTitle, DLDate, DLFlag) VALUES (@DLTitle, @DLDate, @DLFlag)";
            using var command = new SqlCommand(sql, connection);
            command.Parameters.AddWithValue("@DLTitle", title);
            command.Parameters.AddWithValue("@DLDate", parsedDate);
            command.Parameters.AddWithValue("@DLFlag", isDone);
            command.ExecuteNonQuery();

            Console.WriteLine("Дедлайн добавлен.");
        }

        private void ToggleFromConsole()
        {
            Console.Write("Введите DLId: ");
            if (!int.TryParse(Console.ReadLine()?.Trim(), out int id))
            {
                Console.WriteLine("Нужно ввести целое число.");
                return;
            }

            using var connection = new SqlConnection(ConnectionString);
            connection.Open();

            string sql = $"UPDATE {TableName} SET DLFlag = CASE WHEN DLFlag = 1 THEN 0 ELSE 1 END WHERE DLId = @DLId";
            using var command = new SqlCommand(sql, connection);
            command.Parameters.AddWithValue("@DLId", id);

            int affected = command.ExecuteNonQuery();
            Console.WriteLine(affected > 0 ? "Статус обновлён." : $"Запись с DLId = {id} не найдена.");
        }

        private void DeleteFromConsole()
        {
            Console.Write("Введите DLId для удаления: ");
            if (!int.TryParse(Console.ReadLine()?.Trim(), out int id))
            {
                Console.WriteLine("Нужно ввести целое число.");
                return;
            }

            using var connection = new SqlConnection(ConnectionString);
            connection.Open();

            string sql = $"DELETE FROM {TableName} WHERE DLId = @DLId";
            using var command = new SqlCommand(sql, connection);
            command.Parameters.AddWithValue("@DLId", id);

            int affected = command.ExecuteNonQuery();
            Console.WriteLine(affected > 0 ? "Запись удалена." : $"Запись с DLId = {id} не найдена.");
        }
    }
}